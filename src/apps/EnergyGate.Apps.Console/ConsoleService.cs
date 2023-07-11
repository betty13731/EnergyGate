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
using EnergyGate.DeviceFactory.Abstractions;

namespace EnergyGate.Apps.ConsoleClient;

public class ConsoleService : IConsoleService
{
    private readonly IServiceScopeFactory _factory;
    private ITimeService _timeService;  
    CancellationTokenSource cs = new CancellationTokenSource();  
    private const string Title = "Опрос электросчетчиков.";  
   
    public ConsoleService(IServiceScopeFactory factory,ITimeService timeService)
    {
        _timeService = timeService;
        _factory = factory;
    }

    private void DisplayDeviceStatus(object? sender, EventArgs? args)
    {
        ConsoleHelper.WriteLine($"{sender}");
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
        
        var virtualPorts = new List<IVirtualPort>();
        Stopwatch stopWatch = new Stopwatch();
        bool _isStarted = false;
        int _pollType = 0;
  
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
                    Console.WriteLine($"Enter PollType [Default - All Accounts, 3 - Mercury201, 1 - Mercury201 + СЭТ/ПСЧ, 2 - Mercury230]:");
                    var numString = Console.ReadLine() ?? string.Empty;
                    try
                    {
                        var result = int.TryParse(numString, out _pollType);
                    }
                    catch (FormatException ex)
                    {
                        Console.WriteLine(ex.Message);
                    }
                    ShowInfo(trayIcon, $"Enter PollType : {_pollType}");
                }
                { 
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

                        var portService = asyncScope.ServiceProvider.GetRequiredService<IVirtualPortService>();
                        var deviceFactory = asyncScope.ServiceProvider.GetService(typeof(EnergyDeviceFactory)) as EnergyDeviceFactory;
                        var ports = await portService.GetAllPorts(cs.Token);
                        if (ports.Any())
                        {
                            ports.Where(p => p != null && !p.TypeVirtualPort.Equals(PortsFamily.UNKNOWN)).ToList()
                            .ForEach(port =>
                            {
                                virtualPorts?.Add(deviceFactory.GetPortDevice(port));
                            });
                            virtualPorts?.ForEach(port => { port.PortStatusChanged += DisplayDeviceStatus; });
                            if ((virtualPorts?.Count() ?? 0) <= 0) return;
                        }
                    }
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
                                    await pollService.Poll(virtualPorts.Where(p => p.PortDto.ReqInterval.Equals(15)).ToList(), e.PollTime,15, cs.Token)
                                     .ContinueWith(d =>
                                    {
                                        var poll_message = $"Start: {e.PollTime} Stop: {DateTime.Now} Interval: {stopWatch.Elapsed}";
                                        ShowInfo(trayIcon, poll_message);
                                        Console.WriteLine(poll_message);
                                        stopWatch.Stop();
                                    });
                                }
                            };
                //        break;
                //}

                await _timeService.StartAsync(cs.Token);
                if (!_pollType.Equals(2))
                {
                    await using AsyncServiceScope asyncScope = _factory.CreateAsyncScope();
                    var pollService = asyncScope.ServiceProvider.GetRequiredService<IPollService>();
                    await pollService.Poll(virtualPorts.Where(p => p.PortDto.TypeVirtualPort is PortsFamily.USR && p.PortDto.ReqInterval.Equals(-1)).ToList(),null,-1, cs.Token);
                }
                
                _isStarted = true;
            }
            catch (Exception exception)
            {
                Console.WriteLine($"Exception: {exception}");
            }
        }
        virtualPorts?.ForEach(port => { port.PortStatusChanged -= DisplayDeviceStatus; });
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