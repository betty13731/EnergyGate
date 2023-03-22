using System.Text;
using System.Drawing;
using H.NotifyIcon.Core;
using EnergyGate.EntityFramework.Abstractions;
using Microsoft.EntityFrameworkCore;
using System.Net.NetworkInformation;
using EnergyGate.Common.Options;
using EnergyGate.DeviceFactory.Implementation.Factory;
using System.Diagnostics;
using EnergyGate.Domen;

namespace EnergyGate.Apps.ConsoleClient;

public class ConsoleService : IConsoleService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly Dictionary<string, string> _tables = new()
    {
        {
            "ComPorts",
            "Enter with ';': FirstName; LastName; Email"
        },
        {
            "Devices",
            "Enter with ';': Name; Label"
         },
         {
            "Errors",
            "Enter with ';': ClientId (int); CurrencyId (int)"
         }
     };
  
    private readonly EnergyDeviceFactory _deviceFactory;
    private readonly IDevicesContext _context;
    CancellationTokenSource cs = new CancellationTokenSource();
    public ConsoleService(IServiceProvider serviceProvider,EnergyDeviceFactory deviceFactory,IDevicesContext deviceContext)
    {
        _context = deviceContext;
        _serviceProvider = serviceProvider;
        _deviceFactory = deviceFactory;
    }
    public void Run()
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
        new PopupMenuItem("Create Second", (_, _) => CreateSecond()),
        new PopupMenuSeparator(),
        new PopupMenuItem("Show Table", (_, _) => ShowMessage(trayIcon, "message")),
        new PopupMenuItem("Show Info", (_, _) => ShowInfo(trayIcon, "info")),
        new PopupMenuItem("Show Warning", (_, _) => ShowWarning(trayIcon, "warning")),
        new PopupMenuItem("Show Error", (_, _) => ShowError(trayIcon, "error")),
        new PopupMenuItem("Show Custom", (_, _) => ShowCustom(trayIcon, "custom", icon)),
        new PopupMenuSeparator(),
        new PopupSubMenu("SubMenu")
        {
            Items =
            {
                new PopupMenuItem("Item 1", (_, _) => ShowMessage(trayIcon, "Item 1")),
                new PopupSubMenu("SubMenu 2")
                {
                    Items =
                    {
                        new PopupMenuItem("Item 2", (_, _) => ShowMessage(trayIcon, "Item 2")),
                    }
                }
            }
        },
        new PopupMenuSeparator(),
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
        Console.WriteLine("create-second   - Creates second tray icon");
        Console.WriteLine("message [text]  - Shows notification without icon");
        Console.WriteLine("warning [text]  - Shows notification with warning icon");
        Console.WriteLine("error [text]    - Shows notification with error icon");
        Console.WriteLine("custom [text]   - Shows notification with custom icon");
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
                ShowAllTables();
                var line = Console.ReadLine() ?? string.Empty;
                if (line.StartsWith("create-second"))
                {
                    CreateSecond();
                }
                else if (line.StartsWith("message"))
                {
                    ShowMessage(trayIcon, line.Substring("message".Length).TrimStart());
                }
                else if (line.StartsWith("info"))
                {
                    ShowInfo(trayIcon, line.Substring("info".Length).TrimStart());
                }
                else if (line.StartsWith("warning"))
                {
                    ShowWarning(trayIcon, line.Substring("warning".Length).TrimStart());
                }
                else if (line.StartsWith("error"))
                {
                    ShowError(trayIcon, line.Substring("error".Length).TrimStart());
                }
                else if (line.StartsWith("custom"))
                {
                    ShowCustom(trayIcon, line.Substring("custom".Length).TrimStart(), icon);
                }
                else if (line.StartsWith("clear"))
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
                    cs.Cancel();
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
    private async Task<IPStatus> GetIPStatus(string ip ) {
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
        //_logger?.LogInformation(message);
        return replyStatus;
    }
    private async void ShowAllTables()
    {
        var dbOptions = _serviceProvider.GetService(typeof(DbConnectionOptions));
        if (dbOptions != null) 
        {
            if (!(dbOptions is DbConnectionOptions)) return;
            {
                var serverStatus = await GetIPStatus(((DbConnectionOptions)dbOptions).Server);
                if (!serverStatus.Equals(IPStatus.Success)) return;
            }
            if (!(_context as DbContext).Database.CanConnect()) return;
        }
       
        var builder = new StringBuilder();

        foreach (var table in _tables.Keys)
        {
            builder.Append($"{table}\n");
            switch(table)
            {
                case "ComPorts":
                    {                      
                        var ports = _context?.DevicesQueries.GetPortsByType(TypeVirtualPort.MOXA)?.Result;
                        var count = ports?.Count();
                        if (count <= 0) return;
                       
                      
                        var stopWatch = new Stopwatch();                      
                        
                        var portDevices = ports?.Select(p=>_deviceFactory.GetPortDevice(p)).ToList();
                        ParallelOptions parallelOptions = new() {
                            MaxDegreeOfParallelism = count ?? 0
                        };
                        while (!cs.IsCancellationRequested)
                        {
                            var countdownEvent = new CountdownEvent(count ?? 0);
                            stopWatch.Start();
                            
                            await Task.Run(() => Parallel.ForEach(portDevices, (portDevice, token) =>
                            {
                                portDevice?.Pool(cs.Token).GetAwaiter();
                                countdownEvent.Signal();
                            }));

                            countdownEvent.Wait();
                            stopWatch.Stop();
                            Console.WriteLine(stopWatch.Elapsed.ToString());
                            countdownEvent.Dispose();
                        }
                    }
                    break;
            }
            builder.AppendLine();
        }
        Console.WriteLine(builder);
    }
   
static async void CreateSecond()
    {
        // ReSharper disable once UseAwaitUsing
        using var iconStream2 = H.Resources.icon_ico.AsStream();
        using var icon2 = new Icon(iconStream2);
        using var trayIcon2 = new TrayIcon("H.NotifyIcon.Apps.Console.SecondTrayIcon")
        {
            Icon = icon2.Handle,
            ToolTip = "Second Tray Icon",
        };
        trayIcon2.Create();

        Console.WriteLine("Second icon created. It will removed after 5 seconds.");

        await Task.Delay(TimeSpan.FromSeconds(5)).ConfigureAwait(false);

        Console.WriteLine("Second icon removed.");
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
            title: nameof(NotificationIcon.Info),
            message: message,
            icon: NotificationIcon.Info);
        Console.WriteLine(nameof(trayIcon.ShowNotification));
    }

    void ShowWarning(TrayIcon trayIcon, string message)
    {
        trayIcon.ShowNotification(
            title: nameof(NotificationIcon.Warning),
            message: message,
            icon: NotificationIcon.Warning);
        Console.WriteLine(nameof(trayIcon.ShowNotification));
    }

    void ShowError(TrayIcon trayIcon, string message)
    {
        trayIcon.ShowNotification(
            title: nameof(NotificationIcon.Error),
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
