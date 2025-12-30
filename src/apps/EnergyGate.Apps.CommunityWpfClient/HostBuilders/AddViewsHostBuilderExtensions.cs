using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using EnergyGate.Apps.CommunityWpfClient;
using EnergyGate.Apps.CommunityWpfClient.ViewModels;
namespace EnergyGate.Apps.Wpf.HostBuilderExtensions;

public static class AddViewsHostBuilderExtensions
{
    public static IHostBuilder AddViews(this IHostBuilder host)
    {
        host.ConfigureServices(services =>
        {
             services.AddSingleton<MainWindow>(provider => new MainWindow() { DataContext = provider.GetRequiredService<MainWindowViewModel>() });
        });

        return host;
    }
}
