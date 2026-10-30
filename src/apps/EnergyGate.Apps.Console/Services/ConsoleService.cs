using EnergyGate.Apps.Console.Client.Helpers;
using EnergyGate.Apps.Console.Client.Interfaces;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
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
    private ITimeService _timeService;
    CancellationTokenSource cs = new CancellationTokenSource();
    private List<IVirtualPort> virtualPorts;
    private const string Title = "Опрос электросчетчиков.";

    public ConsoleService(IServiceScopeFactory factory, ITimeService timeService)
    {
        _timeService = timeService;
        _factory = factory;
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
    public async void Run()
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
            trayIcon.Dispose();
             await _timeService.StopAsync(cs.Token);
            cs.Cancel();
            Environment.Exit(0);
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

        Stopwatch stopWatch = new Stopwatch();
        bool _isStarted = false;
        int _pollType = 0;

        while (true)
        {
            try
            {
                if (_isStarted)
                {
                    var line = System.Console.ReadLine() ?? string.Empty;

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
                        await _timeService.StopAsync(cs.Token);
                        cs.Cancel();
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
                    var numString = System.Console.ReadLine() ?? string.Empty;
                    try
                    {
                        var result = int.TryParse(numString, out _pollType);
                    }
                    catch (FormatException ex)
                    {
                        System.Console.WriteLine(ex.Message);
                    }
                 
                    ShowInfo(trayIcon, $"Enter PollType : {_pollType}");
                }
                {
                    await using AsyncServiceScope asyncScope = _factory.CreateAsyncScope();
                    var pollService = asyncScope.ServiceProvider.GetRequiredService<IPollService>();

                    virtualPorts = await pollService.GetPorts(PortsFamily.UNKNOWN, cs.Token);
                    if ((virtualPorts?.Count() ?? 0) <= 0) return;
                    virtualPorts?.ForEach(port => { port.StatusChanged += DeviceStatusChanged; });
                }
                    //switch (_pollType)
                //{                 
                //    case 1:
                //        {
                //            _timeService.OnTimeTriggered += async (s,e) =>
                //            {
                //                var isRunning = stopWatch.IsRunning;
                //                ShowInfo(trayIcon, $"TimeTrigger : {e.PollTime} Pool is Running {isRunning}");
                //                if (isRunning)
                //                {
                //                    await Task.Delay(1000);
                //                }
                //                else
                //                {
                //                    stopWatch.Restart();
                //                    await using AsyncServiceScope asyncScope = _factory.CreateAsyncScope();
                //                    var pollService = asyncScope.ServiceProvider.GetRequiredService<IPollService>();
                //                    await pollService.TimeTriggerPool(virtualPorts.Where(p => p.PortDto.TypeVirtualPort is PortsFamily.MOXA && p.PortDto.ReqInterval.Equals(15)).ToList(), e.PollTime, cs.Token)
                //                     .ContinueWith(d =>
                //                    {
                //                        var poll_message = $"Start: {e.PollTime} Stop: {DateTime.Now} Interval: {stopWatch.Elapsed}";
                //                        ShowInfo(trayIcon, poll_message);
                //                        Console.WriteLine(poll_message);
                //                        stopWatch.Stop();
                //                    });
                //                }                                   
                //            };
                //        }
                //        break;
                //    case 2:
                //        _timeService.OnTimeTriggered += async (s, e) =>
                //        {
                //            var isRunning = stopWatch.IsRunning;
                //            ShowInfo(trayIcon, $"TimeTrigger : {e.PollTime} Pool is Running {isRunning}");
                //            if (isRunning)
                //            {
                //                await Task.Delay(1000);
                //            }
                //            else
                //            {
                //                stopWatch.Restart();
                //                await using AsyncServiceScope asyncScope = _factory.CreateAsyncScope();
                //                var pollService = asyncScope.ServiceProvider.GetRequiredService<IPollService>();
                //                await pollService.TimeTriggerPool(virtualPorts.Where(p => p.PortDto.TypeVirtualPort is PortsFamily.USR && p.PortDto.ReqInterval.Equals(15)).ToList(), e.PollTime, cs.Token)
                //                 .ContinueWith(d =>
                //                {
                //                    var poll_message = $"Start: {e.PollTime} Stop: {DateTime.Now} Interval: {stopWatch.Elapsed}";
                //                    ShowInfo(trayIcon, poll_message);
                //                    Console.WriteLine(poll_message);
                //                    stopWatch.Stop();
                //                });
                //            }
                //        };
                //        break;
                //    default:
                _timeService.OnTimeTriggered += async (s, e) =>
                {
                    var isRunning = stopWatch.IsRunning;
                    ShowInfo(trayIcon, $"TimeTrigger : {e.PollTime} Pool is Running {isRunning}");
                    if (isRunning)
                    {
                        await Task.Delay(1000);
                    }
                    else
                    {
                        stopWatch.Restart();
                        await using AsyncServiceScope asyncScope = _factory.CreateAsyncScope();
                        var pollService = asyncScope.ServiceProvider.GetRequiredService<IPollService>();
                      
                        await pollService.Poll(virtualPorts.Where(p => p.ReqInterval.Equals(Intervals.Timered)).ToList(), e.PollTime, Intervals.Timered, cs.Token)
                        .ContinueWith(d =>
                        {
                            var poll_message = $"Start: {e.PollTime} Stop: {DateTime.Now} Interval: {stopWatch.Elapsed}";
                            ShowInfo(trayIcon, poll_message);
                            System.Console.WriteLine(poll_message);
                            stopWatch.Stop();
                        });
                    }
                };
                //        break;
                //}

                await _timeService.StartAsync(cs.Token);
                if (!_pollType.Equals(4))
                {
                    await using AsyncServiceScope asyncScope = _factory.CreateAsyncScope();
                    var pollService = asyncScope.ServiceProvider.GetRequiredService<IPollService>();
                    await pollService.Poll(virtualPorts.Where(p => p.Family is PortsFamily.USR && p.ReqInterval.Equals(Intervals.Cycled)).ToList(), null, Intervals.Cycled, cs.Token);
                }

                _isStarted = true;
            }
            catch (Exception exception)
            {
                System.Console.WriteLine($"Exception: {exception}");
            }
        }
        virtualPorts?.ForEach(port => { port.StatusChanged -= DeviceStatusChanged; });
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

    static void ShowCustom(TrayIcon trayIcon, string message, Icon icon)
    {
        trayIcon.ShowNotification(
            title: "Custom",
            message: message,
            customIconHandle: icon.Handle);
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