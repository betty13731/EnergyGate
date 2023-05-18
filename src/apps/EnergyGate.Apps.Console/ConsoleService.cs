using System.Drawing;
using H.NotifyIcon.Core;
using System.Net.NetworkInformation;
using EnergyGate.Common.Options;
using EnergyGate.DeviceFactory.Implementation.Factory;
using System.Diagnostics;
using EnergyGate.Common.Enums;
using Microsoft.Extensions.DependencyInjection;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Services;

namespace EnergyGate.Apps.ConsoleClient;

public class ConsoleService : IConsoleService
{
    private readonly IServiceScopeFactory _factory;
    private ITimeService _timeService;  
    CancellationTokenSource cs = new CancellationTokenSource();
    Stopwatch stopWatch = new Stopwatch();
    private const string Title = "Опрос электросчетчиков.";
    public bool IsPoll => stopWatch.IsRunning;
    private bool _isStarted = false;
    private int _pollType = 0;
    private List<IVirtualPort> _virtualPorts = new List<IVirtualPort>();
    public List<IVirtualPort> VirtualPorts => _virtualPorts;
    public ConsoleService(IServiceScopeFactory factory,ITimeService timeService)
    {
        _timeService = timeService;
        _factory = factory;
    }

    private void ConsoleDisplayMessage(string text)
    {
        ConsoleHelper.WriteLine(text);
    }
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
       // new PopupMenuItem("Create Second", (_, _) => CreateSecond()),
       // new PopupMenuSeparator(),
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

        Console.WriteLine("TrayIcon created.");
        Console.WriteLine("Available commands:");
        Console.WriteLine("clear           - Clears notifications");
        Console.WriteLine("set-focus       - Sets focus on tray icon");
        Console.WriteLine("remove          - Removes tray icon");
        Console.WriteLine("create          - Creates tray icon");
        Console.WriteLine("show            - Shows tray icon");
        Console.WriteLine("hide            - Hides tray icon");
        Console.WriteLine("exit            - Closes console application and clears resources.");
       
        while (true)
        {
            try
            {
                if (_isStarted)
                {
                    var line = Console.ReadLine() ?? string.Empty;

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
                        Console.WriteLine($"Exit.");

                        await _timeService.StopAsync(cs.Token);
                        ClearNotifications(trayIcon);
                        cs.Cancel();
                        ShowInfo(trayIcon, $"Прервано");
                        break;
                    }
                    else
                    {
                        Console.WriteLine($"Command {line} not found.");
                    }
                    continue;
                }
                {
                    Console.WriteLine($"Enter PollType [Default - All Accounts, or 0 - only Mercury201, 1 - Mercury201 + СЭТ/ПСЧ, 2 - Mercury230]:");
                    var numString = Console.ReadLine() ?? string.Empty;
                    try
                    {
                        var result = int.TryParse(numString, out _pollType);
                    }
                    catch (FormatException ex)
                    {
                        Console.WriteLine(ex.Message);
                    }
                }
                await using AsyncServiceScope asyncScope = _factory.CreateAsyncScope();

                var dbOptions = asyncScope.ServiceProvider.GetService(typeof(DbConnectionOptions));
                if (dbOptions != null)
                {
                    if (!(dbOptions is DbConnectionOptions)) return;
                    {
                        var serverStatus = await GetIPStatus(((DbConnectionOptions)dbOptions).Server);
                        if (!serverStatus.Equals(IPStatus.Success)) return;
                    }
                    // if (!(_context as DbContext).Database.CanConnect()) return;
                }
                {
                    var portService = asyncScope.ServiceProvider.GetRequiredService<IVirtualPortSevice>();
                    var ports = portService.GetAllPorts(cs.Token)?.Result;
               
                    var deviceFactory = asyncScope.ServiceProvider.GetService(typeof(EnergyDeviceFactory)) as EnergyDeviceFactory;
                    foreach (var port in ports.Where(p => p != null && !p.TypeVirtualPort.Equals(TypeVirtualPort.UNKNOWN)))
                    {
                        //  if (port.TypeVirtualPort is TypeVirtualPort.USR && port.ReqInterval == -1) 
                        VirtualPorts.Add(deviceFactory.GetPortDevice(port));
                    }
                }
                var count = VirtualPorts?.Count() ?? 0;
                if (count <= 0) return;

                switch (_pollType)
                {
                    case 0:
                        {
                            await _timeService.StartAsync(cs.Token);
                            await PortsInfinite(trayIcon, VirtualPorts.Where(p => p.PortDto.TypeVirtualPort is TypeVirtualPort.USR && p.PortDto.ReqInterval == -1), cs.Token);
                        }
                        break;
                    case 1:
                        {
                            _timeService.OnTimeTriggered += async (pollDate) =>
                            {
                                var isRunning = IsPoll;
                                ShowInfo(trayIcon, $"TimeTrigger : {pollDate} Pool is Running {isRunning}");
                                if (isRunning)
                                {
                                    await Task.Delay(1000);
                                }
                                else await PortsPool(trayIcon, VirtualPorts.Where(p => p.PortDto.TypeVirtualPort is TypeVirtualPort.MOXA && p.PortDto.ReqInterval != -1).ToList(), pollDate, cs.Token);
                            };
                            await _timeService.StartAsync(cs.Token);
                            await PortsInfinite(trayIcon, VirtualPorts.Where(p => p.PortDto.TypeVirtualPort is TypeVirtualPort.USR && p.PortDto.ReqInterval == -1), cs.Token);
                        }
                        break;
                    case 2:
                        {
                            _timeService.OnTimeTriggered += async (pollDate) =>
                            {
                                var isRunning = IsPoll;
                                ShowInfo(trayIcon, $"TimeTrigger : {pollDate} Pool is Running {isRunning}");
                                if (isRunning)
                                {
                                    await Task.Delay(1000);
                                }
                                else await PortsPool(trayIcon, VirtualPorts.Where(p => p.PortDto.TypeVirtualPort is TypeVirtualPort.USR && p.PortDto.ReqInterval != -1
                                   // && p.PortDto.Id.Equals(28)
                                    ).ToList(), pollDate, cs.Token);
                            };
                            await _timeService.StartAsync(cs.Token);
                        }
                        break;
                    default:
                        {
                            _timeService.OnTimeTriggered += async (pollDate) =>
                            {
                                var isRunning = IsPoll;
                                ShowInfo(trayIcon, $"TimeTrigger : {pollDate} Pool is Running {isRunning}");
                                if (isRunning)
                                {
                                    await Task.Delay(1000);
                                }
                                else await PortsPool(trayIcon, VirtualPorts.Where(p => p.PortDto.ReqInterval != -1).ToList(), pollDate, cs.Token);
                            };
                            await _timeService.StartAsync(cs.Token);
                            await PortsInfinite(trayIcon, VirtualPorts.Where(p => p.PortDto.TypeVirtualPort is TypeVirtualPort.USR && p.PortDto.ReqInterval == -1), cs.Token);
                        }
                        break;
                }
                  
                _isStarted = true;
            }
            catch (Exception exception)
            {
                Console.WriteLine($"Exception: {exception}");
            }
        }
    }
    private async Task<IPStatus> GetIPStatus(string ip) {
        var replyStatus = IPStatus.Unknown;
        var message = $"{ip} Status:";
        try {
            var ping = new Ping();
            var pingReply = await ping.SendPingAsync(ip);
            replyStatus = pingReply.Status;
            message = $"{message}{replyStatus}";
        }
        catch (Exception ex) {
            message = $"{message}{ex.Message}";
        }
        return replyStatus;
    }

    private async Task PortsInfinite(TrayIcon icon,IEnumerable<IVirtualPort> virtualPorts, CancellationToken Cancel = default)
    {
        Task.Factory.StartNew(async () =>
        {
            while (!Cancel.IsCancellationRequested)
            {
                foreach (var port in virtualPorts)
                {
                    port.DisplayMessage += ConsoleDisplayMessage;
                    var result = port.Pool(null, null, Cancel).GetAwaiter().GetResult();
                    if (port.AccPoints.Where(p => p.AccPointDto.IsUpdated).Any())
                    {
                        var items = (from point in port.AccPoints
                                     where point.AccPointDto.IsUpdated
                                     select point.AccPointDto).ToList();
                        await using AsyncServiceScope asyncScope = _factory.CreateAsyncScope();                        
                            var service = asyncScope.ServiceProvider.GetRequiredService<IVirtualPortSevice>();
                            await service.UpdatePoints(items, Cancel);
                    }
                }
                foreach (var port in virtualPorts)
                {
                    port.DisplayMessage -= ConsoleDisplayMessage;
                }
                await Task.Delay(1000);
            }
            Console.WriteLine("Exit");
        }, Cancel);
    }

    private async Task PortsPool(TrayIcon icon, List<IVirtualPort> virtualPorts,DateTime? pollDate, CancellationToken Cancel = default)
    {
        var count = virtualPorts?.Count() ?? 0;
        if (count <= 0) return;
        stopWatch.Restart();
        ParallelOptions parallelOptions = new() {MaxDegreeOfParallelism = 10};       
        var countdownEvent = new CountdownEvent(count);
        var energyDate = pollDate?.Minute == 56 ? pollDate : null;
        countdownEvent.Reset(count);          

            IEnumerable<(int id, DateTime date)>? powerDates = null;
            List<(IVirtualPort port, IEnumerable<(int id, DateTime date)>? dates)> context = new();
            if (energyDate is null)
            {
    //опрос профилей
                await using AsyncServiceScope asyncScope = _factory.CreateAsyncScope();
                var service = asyncScope.ServiceProvider.GetRequiredService<IPointDataService>();
                powerDates = await service.GetLastPowerDates(Cancel);
            }

            virtualPorts?.ForEach(port =>
            {
                port.DisplayMessage += ConsoleDisplayMessage;
                if (powerDates is null)
                {
                    context?.Add((port, null));
                }
                else
                {
                    var dates = (from pair in powerDates
                                 join point in port?.AccPoints on pair.id equals point.AccPointDto.Id
                                 select pair).ToList() ?? null;
                    context?.Add((port, dates));
                }
            });
            Parallel.ForEach(context, (data, token) =>
            {               
                var result = data.port.Pool(energyDate,data.dates, Cancel).GetAwaiter().GetResult();
                countdownEvent.Signal();
            });       
            countdownEvent.Wait();
            virtualPorts?.ForEach(async port =>
            {
                if (port.AccPoints.Where(p => p.AccPointDto.IsUpdated).Any())
                {
                    var items = (from point in port.AccPoints
                                 where point.AccPointDto.IsUpdated
                                 select point.AccPointDto).ToList();
                    { 
                        await using AsyncServiceScope asyncScope = _factory.CreateAsyncScope();                    
                        var service = asyncScope.ServiceProvider.GetRequiredService<IVirtualPortSevice>();
                        await service.UpdatePoints(items, Cancel);
                    }
                }
                port.DisplayMessage -= ConsoleDisplayMessage;
            });
        {
            if (energyDate != null)
            {
                var inquiryContext = new DbCommandContext(DbCommandType.InsertInquiry,
                        new Dictionary<string, object>() {{ "@date", energyDate }});
                await using AsyncServiceScope asyncScope = _factory.CreateAsyncScope();
                var service = asyncScope.ServiceProvider.GetRequiredService<IPointDataService>();
                await service.ExecuteBatchCommand(new List<DbCommandContext>() { inquiryContext }, Cancel);
            }
        }
            var poll_message = $"Start: {pollDate} Stop: {DateTime.Now} Interval: {stopWatch.Elapsed}";
            ShowInfo(icon,poll_message);
            Console.WriteLine(poll_message);
            countdownEvent.Dispose();
            stopWatch.Stop();
    }
     void ShowMessage(TrayIcon trayIcon, string message)
    {
        trayIcon.ShowNotification(
            title: nameof(NotificationIcon.None),
            message: message,
            icon: NotificationIcon.None);
        Console.WriteLine(nameof(trayIcon.ShowNotification));
    }

     void ShowInfo(TrayIcon trayIcon, string message)
    {
        trayIcon.ShowNotification(
            title: $"{Title} {nameof(NotificationIcon.Info)}",
            message: message,
            icon: NotificationIcon.Info);
        Console.WriteLine(nameof(trayIcon.ShowNotification));
    }

    void ShowWarning(TrayIcon trayIcon, string message)
    {
        trayIcon.ShowNotification(
            title: $"{Title} {nameof(NotificationIcon.Warning)}",
            message: message,
            icon: NotificationIcon.Warning);
        Console.WriteLine(nameof(trayIcon.ShowNotification));
    }

    void ShowError(TrayIcon trayIcon, string message)
    {
        trayIcon.ShowNotification(
            title: $"{Title} {nameof(NotificationIcon.Error)}",
            message: message,
            icon: NotificationIcon.Error);
        Console.WriteLine(nameof(trayIcon.ShowNotification));
    }

    static void ShowCustom(TrayIcon trayIcon, string message, Icon icon)
    {
        trayIcon.ShowNotification(
            title: "Custom",
            message: message,
            customIcon: icon.Handle);
        Console.WriteLine(nameof(trayIcon.ShowNotification));
    }

    static void ClearNotifications(TrayIcon trayIcon)
    {
        trayIcon.ClearNotifications();
        Console.WriteLine(nameof(trayIcon.ClearNotifications));
    }

    static void SetFocus(TrayIcon trayIcon)
    {
        trayIcon.SetFocus();
        Console.WriteLine(nameof(trayIcon.SetFocus));
    }

    static void Remove(TrayIcon trayIcon)
    {
        trayIcon.Remove();
        Console.WriteLine(nameof(trayIcon.Remove));
    }

    static void Create(TrayIcon trayIcon)
    {
        trayIcon.Create();
        Console.WriteLine(nameof(trayIcon.Create));
    }

    static void Show(TrayIcon trayIcon)
    {
        trayIcon.Show();
        Console.WriteLine(nameof(trayIcon.Show));
    }

    static void Hide(TrayIcon trayIcon)
    {
        trayIcon.Hide();
        Console.WriteLine(nameof(trayIcon.Hide));
    }
}