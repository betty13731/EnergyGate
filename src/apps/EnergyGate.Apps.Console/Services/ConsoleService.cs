using EnergyGate.Apps.Console.Client.Helpers;
using EnergyGate.Apps.Console.Client.Interfaces;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Services;
using EnergyGate.Common.Enums;
using EnergyGate.DeviceFactory.Abstractions;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using H.NotifyIcon.Core;
using Microsoft.Extensions.DependencyInjection;
using System.Diagnostics;
using System.Drawing;
namespace EnergyGate.Apps.Console.Client.Services;

/// <summary>Запускает опрос устройств и предоставляет управление через консоль и значок области уведомлений.</summary>
public class ConsoleService : IConsoleService
{
    private readonly IServiceScopeFactory _factory;
    private readonly ITimeService _timeService;
    private readonly CancellationTokenSource _cancellation = new();
    private CancellationToken Token => _cancellation.Token;
    private List<IVirtualPort> virtualPorts;
    private readonly object _pollSync = new();
    private readonly NonQueuingTaskGate _timedPollGate = new();
    private bool _timedPollingEnabled;
    private Task _cycledPollingTask = Task.CompletedTask;
    private EventHandler<PollTimeArgs>? _timedPollingHandler;
    private const string Title = "Опрос электросчетчиков.";

    public ConsoleService(IServiceScopeFactory factory, ITimeService timeService)
    {
        _timeService = timeService;
        _factory = factory;
    }

    private void StartTimedPoll(PollTimeArgs args, TrayIcon trayIcon)
    {
        bool started;
        lock (_pollSync)
        {
            if (!_timedPollingEnabled || Token.IsCancellationRequested)
                return;
            started = _timedPollGate.TryStart(() => RunTimedPollAsync(args.PollTime, trayIcon));
        }

        if (!started)
            System.Console.WriteLine($"Опрос {args.PollTime} пропущен: предыдущий опрос ещё выполняется.");
    }

    private async Task RunTimedPollAsync(DateTime pollTime, TrayIcon trayIcon)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            Token.ThrowIfCancellationRequested();
            await using var scope = _factory.CreateAsyncScope();
            var pollService = scope.ServiceProvider.GetRequiredService<IPollService>();
            await pollService.Poll(virtualPorts.Where(p => p.ReqInterval == Intervals.Timered).ToList(), pollTime, Intervals.Timered, Token);
            Token.ThrowIfCancellationRequested();
            var message = $"Start: {pollTime} Stop: {DateTime.Now} Interval: {stopwatch.Elapsed}";
            ShowInfo(trayIcon, message);
            System.Console.WriteLine(message);
        }
        catch (OperationCanceledException) when (Token.IsCancellationRequested)
        {
            System.Console.WriteLine($"Опрос {pollTime} отменён.");
        }
        catch (Exception exception)
        {
            System.Console.WriteLine($"Ошибка опроса {pollTime}: {exception}");
        }
    }

    private async Task RunCycledPollAsync(TaskCompletionSource completion)
    {
        try
        {
            Token.ThrowIfCancellationRequested();
            await using var scope = _factory.CreateAsyncScope();
            var pollService = scope.ServiceProvider.GetRequiredService<IPollService>();
            await pollService.Poll(virtualPorts.Where(p => p.Family is PortsFamily.USR && p.ReqInterval == Intervals.Cycled).ToList(), null, Intervals.Cycled, Token);
        }
        catch (OperationCanceledException) when (Token.IsCancellationRequested)
        {
            System.Console.WriteLine("Циклический опрос отменён.");
        }
        catch (Exception exception)
        {
            System.Console.WriteLine($"Ошибка циклического опроса: {exception}");
        }
        finally
        {
            completion.TrySetResult();
        }
    }

    private async Task StopPollingAsync()
    {
        Task timedPoll;
        Task cycledPoll;
        EventHandler<PollTimeArgs>? handler;
        lock (_pollSync)
        {
            _timedPollingEnabled = false;
            handler = _timedPollingHandler;
            _timedPollingHandler = null;
            timedPoll = _timedPollGate.ActiveTask;
            cycledPoll = _cycledPollingTask;
        }
        if (handler is not null)
            _timeService.OnTimeTriggered -= handler;
        try
        {
            await _cancellation.CancelAsync();
        }
        catch (Exception exception)
        {
            System.Console.WriteLine($"Ошибка отмены опроса: {exception}");
        }
        try
        {
            await _timeService.StopAsync(CancellationToken.None);
        }
        finally
        {
            await Task.WhenAll(timedPoll, cycledPoll);
        }
    }

    private void DeviceStatusChanged(object? sender, EventArgs? args)
    {
        try
        { ConsoleHelper.WriteLine($"{sender}");

        }
        catch(Exception ex)
        {
            System.Console.WriteLine($"Exception:{ex.Message} {ex.StackTrace}");
        }

    }
    /// <summary>Поднимает меню управления, получает устройства и обрабатывает команды запуска.</summary>
    public async Task RunAsync()
    {
        using var iconStream = H.Resources.Red_ico.AsStream();
        using var icon = new Icon(iconStream);
        using var trayIcon = new TrayIconWithContextMenu
        {
            Icon = icon.Handle,
            ToolTip = "ToolTip",
        };

        trayIcon.ContextMenu = new PopupMenu
        {
            Items =
    {
        new PopupMenuItem("Show Table", (_, _) => ShowMessage(trayIcon, "message")),
        new PopupMenuItem("Show Info", (_, _) => ShowInfo(trayIcon, "info")),
        new PopupMenuItem("Show Warning", (_, _) => ShowWarning(trayIcon, "warning")),
        new PopupMenuItem("Show Error", (_, _) => ShowError(trayIcon, "error")),
        new PopupMenuItem("Remove", (_, _) => Remove(trayIcon)),
        new PopupMenuItem("Hide", (_, _) => Hide(trayIcon)),
        new PopupMenuSeparator(),
        new PopupMenuItem("Exit", async (_, _) =>
        {
            try
            {
                await StopPollingAsync();
            }
            catch (Exception exception)
            {
                System.Console.WriteLine($"Ошибка остановки опроса: {exception}");
            }
        }),
    },
        };
        trayIcon.Create();

        System.Console.WriteLine("TrayIcon created.");
        System.Console.WriteLine("Available commands:");
        System.Console.WriteLine("clear           - Clears notifications");
        System.Console.WriteLine("set-focus       - Sets focus on tray icon");
        System.Console.WriteLine("remove          - Removes tray icon");
        System.Console.WriteLine("create          - Creates tray icon");
        System.Console.WriteLine("show            - Shows tray icon");
        System.Console.WriteLine("hide            - Hides tray icon");
        System.Console.WriteLine("exit            - Closes console application and clears resources.");

        bool _isStarted = false;
        int pollType = 0;

        try
        {
        while (true)
        {
            try
            {
                if (_isStarted)
                {
                    var input = await System.Console.In.ReadLineAsync(Token);
                    if (input is null)
                        break;
                    var line = input;

                    if (line.StartsWith("clear"))
                    {
                        ClearNotifications(trayIcon);
                    }
                    else if (line.StartsWith("set-focus"))
                    {
                        SetFocus(trayIcon);
                    }
                    else if (line.StartsWith("remove"))
                    {
                        Remove(trayIcon);
                    }
                    else if (line.StartsWith("create"))
                    {
                        Create(trayIcon);
                    }
                    else if (line.StartsWith("show"))
                    {
                        Show(trayIcon);
                    }
                    else if (line.StartsWith("hide"))
                    {
                        Hide(trayIcon);
                    }
                    else if (line.StartsWith("exit"))
                    {
                        System.Console.WriteLine($"Exit.");
                        await StopPollingAsync();
                        ShowInfo(trayIcon, $"Прервано");
                        break;
                    }
                    else
                    {
                        System.Console.WriteLine($"Command {line} not found.");
                    }
                    continue;
                }
                {
                    System.Console.WriteLine($"Enter PollType [Default - All Accounts, 3 - Mercury201, 1 - Mercury201 + СЭТ/ПСЧ, 2 - Mercury230], 4 - Mercury234 ц15:");
                    var numString = await System.Console.In.ReadLineAsync(Token);
                    if (numString is null)
                        break;
                    int.TryParse(numString, out pollType);
                    ShowInfo(trayIcon, $"Enter PollType : {pollType}");
                }
                {
                    await using AsyncServiceScope asyncScope = _factory.CreateAsyncScope();
                    var gateway = asyncScope.ServiceProvider.GetRequiredService<IDataGateway>();
                    var database = (await gateway.CheckDatabaseAvailabilityAsync(DatabaseAvailabilityScope.Primary, Token)).Single();
                    if (!database.IsConnectionAvailable)
                    {
                        ShowError(trayIcon, $"{database.Name} ({database.Endpoint}): {database.ConnectionStatusText}");
                        break;
                    }

                    var pollService = asyncScope.ServiceProvider.GetRequiredService<IPollService>();
                    virtualPorts = await pollService.GetPorts(PortsFamily.UNKNOWN, Token);
                    if (virtualPorts.Count == 0)
                    {
                        ShowWarning(trayIcon, "Не найдены порты для опроса.");
                        break;
                    }
                    virtualPorts.ForEach(port => { port.StatusChanged += DeviceStatusChanged; });
                }
                _timedPollingHandler = (_, e) => StartTimedPoll(e, trayIcon);
                lock (_pollSync)
                {
                    _timedPollingEnabled = true;
                    _timeService.OnTimeTriggered += _timedPollingHandler;
                }

                await _timeService.StartAsync(Token);
                TaskCompletionSource? cycledCompletion = null;
                lock (_pollSync)
                {
                    if (_timedPollingEnabled && !Token.IsCancellationRequested && pollType != 4)
                    {
                        cycledCompletion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                        _cycledPollingTask = cycledCompletion.Task;
                    }
                }
                if (cycledCompletion is not null)
                    _ = RunCycledPollAsync(cycledCompletion);

                _isStarted = true;
            }
            catch (OperationCanceledException) when (Token.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                System.Console.WriteLine($"Exception: {exception}");
                await StopPollingAsync();
                break;
            }
        }
        }
        finally
        {
            try
            {
                await StopPollingAsync();
            }
            catch (Exception exception)
            {
                System.Console.WriteLine($"Ошибка завершения опроса: {exception}");
            }
            finally
            {
                virtualPorts?.ForEach(port => { port.StatusChanged -= DeviceStatusChanged; });
                _cancellation.Dispose();
            }
        }
    }

    void ShowMessage(TrayIcon trayIcon, string message)
    {
        trayIcon.ShowNotification(
            title: nameof(NotificationIcon.None),
            message: message,
            icon: NotificationIcon.None);
    }

    void ShowInfo(TrayIcon trayIcon, string message)
    {
        trayIcon.ShowNotification(
            title: $"{Title} {nameof(NotificationIcon.Info)}",
            message: message,
            icon: NotificationIcon.Info);
        System.Console.WriteLine(nameof(trayIcon.ShowNotification));
    }

    void ShowWarning(TrayIcon trayIcon, string message)
    {
        trayIcon.ShowNotification(
            title: $"{Title} {nameof(NotificationIcon.Warning)}",
            message: message,
            icon: NotificationIcon.Warning);
        System.Console.WriteLine(nameof(trayIcon.ShowNotification));
    }

    void ShowError(TrayIcon trayIcon, string message)
    {
        trayIcon.ShowNotification(
            title: $"{Title} {nameof(NotificationIcon.Error)}",
            message: message,
            icon: NotificationIcon.Error);
        System.Console.WriteLine(nameof(trayIcon.ShowNotification));
    }

    static void ClearNotifications(TrayIcon trayIcon)
    {
        trayIcon.ClearNotifications();
        System.Console.WriteLine(nameof(trayIcon.ClearNotifications));
    }

    static void SetFocus(TrayIcon trayIcon)
    {
        trayIcon.SetFocus();
        System.Console.WriteLine(nameof(trayIcon.SetFocus));
    }

    static void Remove(TrayIcon trayIcon)
    {
        trayIcon.Remove();
        System.Console.WriteLine(nameof(trayIcon.Remove));
    }

    static void Create(TrayIcon trayIcon)
    {
        trayIcon.Create();
        System.Console.WriteLine(nameof(trayIcon.Create));
    }

    static void Show(TrayIcon trayIcon)
    {
        trayIcon.Show();
        System.Console.WriteLine(nameof(trayIcon.Show));
    }

    static void Hide(TrayIcon trayIcon)
    {
        trayIcon.Hide();
        System.Console.WriteLine(nameof(trayIcon.Hide));
    }
}