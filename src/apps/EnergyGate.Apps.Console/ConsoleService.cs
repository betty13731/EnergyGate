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

namespace EnergyGate.Apps.ConsoleClient;

public class ConsoleService : IConsoleService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly EnergyDeviceFactory _deviceFactory;

    //  private readonly IVirtualPortSevice _virtualPortService;
    CancellationTokenSource cs = new CancellationTokenSource();
    Stopwatch stopWatch = new Stopwatch();
    private const string Title = "Опрос электросчетчиков.";
    public bool IsPoll => stopWatch.IsRunning;
    public ConsoleService(IServiceProvider serviceProvider, EnergyDeviceFactory deviceFactory)//,IVirtualPortSevice virtualPortService)
    {
        // _virtualPortService = virtualPortService;
        _serviceProvider = serviceProvider;
        _deviceFactory = deviceFactory;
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
    //    new PopupMenuItem("Show Custom", (_, _) => ShowCustom(trayIcon, "custom", icon)),
        //new PopupMenuSeparator(),
        //new PopupSubMenu("SubMenu")
        //{
        //    Items =
        //    {
        //        new PopupMenuItem("Item 1", (_, _) => ShowMessage(trayIcon, "Item 1")),
        //        new PopupSubMenu("SubMenu 2")
        //        {
        //            Items =
        //            {
        //                new PopupMenuItem("Item 2", (_, _) => ShowMessage(trayIcon, "Item 2")),
        //            }
        //        }
        //    }
        //},
        //new PopupMenuSeparator(),
        new PopupMenuItem("Remove", (_, _) => Remove(trayIcon)),
        new PopupMenuItem("Hide", (_, _) => Hide(trayIcon)),
        new PopupMenuSeparator(),
        new PopupMenuItem("Exit", (_, _) =>
        {
            trayIcon.Dispose();
            cs.Cancel();
            Environment.Exit(0);
        }),
    },
        };
        trayIcon.Create();

        Console.WriteLine("TrayIcon created.");
        Console.WriteLine("Available commands:");
        //Console.WriteLine("create-second   - Creates second tray icon");
        //Console.WriteLine("message [text]  - Shows notification without icon");
        //Console.WriteLine("warning [text]  - Shows notification with warning icon");
        //Console.WriteLine("error [text]    - Shows notification with error icon");
        //Console.WriteLine("custom [text]   - Shows notification with custom icon");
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
                var dbOptions = _serviceProvider.GetService(typeof(DbConnectionOptions));
                if (dbOptions != null)
                {
                    if (!(dbOptions is DbConnectionOptions)) return;
                    {
                        var serverStatus = await GetIPStatus(((DbConnectionOptions)dbOptions).Server);
                        if (!serverStatus.Equals(IPStatus.Success)) return;
                    }
                    // if (!(_context as DbContext).Database.CanConnect()) return;
                }
                await PortsInfinite(trayIcon, cs.Token);
                await PortsPool(trayIcon,cs.Token);
                var line = Console.ReadLine() ?? string.Empty;
                //if (line.StartsWith("create-second"))
                //{
                //    CreateSecond();
                //}
                //else if (line.StartsWith("message"))
                //{
                //    ShowMessage(trayIcon, line.Substring("message".Length).TrimStart());
                //}
                //else if (line.StartsWith("info"))
                //{
                //    ShowInfo(trayIcon, line.Substring("info".Length).TrimStart());
                //}
                //else if (line.StartsWith("warning"))
                //{
                //    ShowWarning(trayIcon, line.Substring("warning".Length).TrimStart());
                //}
                //else if (line.StartsWith("error"))
                //{
                //    ShowError(trayIcon, line.Substring("error".Length).TrimStart());
                //}
                //else if (line.StartsWith("custom"))
                //{
                //    ShowCustom(trayIcon, line.Substring("custom".Length).TrimStart(), icon);
                //}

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
                    ClearNotifications(trayIcon);
                    cs.Cancel();
                    ShowInfo(trayIcon, $"Прервано");
                    break;
                }
                else
                {
                    Console.WriteLine($"Command {line} not found.");
                }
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
    private async Task PortsInfinite(TrayIcon icon,CancellationToken Cancel = default)
    {
        int period = -1;
        List<IVirtualPort> portsPool = new();
        using (IServiceScope scope = _serviceProvider.CreateScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<IVirtualPortSevice>();
            var ports = service.GetAllPorts(Cancel)?.Result;
            foreach (var port in ports)
            {
                if (port is null || port.TypeVirtualPort is TypeVirtualPort.UNKNOWN) continue;
                if (port.TypeVirtualPort is TypeVirtualPort.USR && port.ReqInterval == period) portsPool.Add(_deviceFactory.GetPortDevice(port));
            }
        }
        var count = portsPool?.Count() ?? 0;
        if (count <= 0) return;
        Task.Factory.StartNew(async () =>
        {
            while (!Cancel.IsCancellationRequested)
            {
                foreach (var port in portsPool)
                {
                    port.DisplayMessage += ConsoleDisplayMessage;
                    var result = port.Pool(null, null, Cancel).GetAwaiter().GetResult();
                    if (port.AccPoints.Where(p => p.AccPointDto.IsUpdated).Any())
                    {
                        var items = (from point in port.AccPoints
                                     where point.AccPointDto.IsUpdated
                                     select point.AccPointDto).ToList();
                        using (IServiceScope scope = _serviceProvider.CreateAsyncScope())
                        {
                            var service = scope.ServiceProvider.GetRequiredService<IVirtualPortSevice>();
                            await service.UpdatePoints(items, Cancel);
                        }
                    }

                }
                foreach (var port in portsPool)
                {
                    port.DisplayMessage -= ConsoleDisplayMessage;
                }
                await Task.Delay(1000);
            }
            Console.WriteLine("Exit");
        }, Cancel);
    }

    private async Task PortsPool(TrayIcon icon, CancellationToken Cancel = default)
    {
        int period = 15;
        List<IVirtualPort> portsPool =  new();
        using (IServiceScope scope = _serviceProvider.CreateScope())
        {
            var service= scope.ServiceProvider.GetRequiredService<IVirtualPortSevice>();
            var ports = service.GetAllPorts(Cancel)?.Result;
            foreach (var port in ports)
            {
                if (port is null || port.TypeVirtualPort is TypeVirtualPort.UNKNOWN) continue;
                if (port.TypeVirtualPort is TypeVirtualPort.MOXA && port.ReqInterval == period)
                    portsPool.Add(_deviceFactory.GetPortDevice(port));
            }
        }
        var count = portsPool?.Count() ?? 0;
        if (count <= 0) return;                     
                      
        ParallelOptions parallelOptions = new() {MaxDegreeOfParallelism = 10};       
        var countdownEvent = new CountdownEvent(count);       
        while (!Cancel.IsCancellationRequested)
        {
            countdownEvent.Reset(count);
            stopWatch.Restart();

            DateTime? pollDate = null;// DateTime.Now;
            IEnumerable<(int id, DateTime date)>? powerDates = null;
            List<(IVirtualPort port, IEnumerable<(int id, DateTime date)>? dates)> context = new();
            if (pollDate is null)
            {
                using (IServiceScope scope = _serviceProvider.CreateScope())
                {
                    var service = scope.ServiceProvider.GetRequiredService<IPointDataService>();
                    powerDates = await service.GetLastPowerDates(Cancel);
                }
            }         
        
            portsPool?.ForEach(port =>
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
                var result = data.port.Pool(pollDate,data.dates, Cancel).GetAwaiter().GetResult();
                countdownEvent.Signal();
            });       
            countdownEvent.Wait();
            portsPool?.ForEach(async port =>
            {
                if (port.AccPoints.Where(p => p.AccPointDto.IsUpdated).Any())
                {
                    var items = (from point in port.AccPoints
                                 where point.AccPointDto.IsUpdated
                                 select point.AccPointDto).ToList();
                    using (IServiceScope scope = _serviceProvider.CreateAsyncScope())
                    {
                        var service = scope.ServiceProvider.GetRequiredService<IVirtualPortSevice>();
                        await service.UpdatePoints(items, Cancel);
                    }
                }
                port.DisplayMessage -= ConsoleDisplayMessage;
            });
            stopWatch.Stop();
            ShowInfo(icon, $"Опрос {count} портов : {stopWatch.Elapsed}");
            Console.WriteLine($"Опрос {count} портов : {stopWatch.Elapsed}");
            await Task.Delay(10000, Cancel);
        }
        countdownEvent.Dispose();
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
