using Avalonia;

namespace EnergyGate.Apps.Avalonia12.Client;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
        => BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .UseSkia()
            .WithInterFont()
//#if DEBUG
//            .WithDeveloperTools()
//#endif
            .LogToTrace();
}
