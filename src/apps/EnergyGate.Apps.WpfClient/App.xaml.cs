using System.Windows;
using H.NotifyIcon;

namespace EnergyGate.Apps.WpfClient;

/// <summary>
/// Simple application. Check the XAML for comments.
/// </summary>
public partial class App : Application
{
    private TaskbarIcon? notifyIcon;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        //create the notifyicon (it's a resource declared in NotifyIconResources.xaml
        notifyIcon = (TaskbarIcon)FindResource("NotifyIcon");
        notifyIcon.ForceCreate(true);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        notifyIcon?.Dispose(); //the icon would clean up automatically, but this is cleaner
        base.OnExit(e);
    }
}