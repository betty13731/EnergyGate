#define HAS_WPF
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using EnergyGate.Apps.Wpf.Client;
using EnergyGate.Apps.Wpf.Client.ViewModels;
using EnergyGate.Clients.Common.ViewModels;

namespace EnergyGate.Apps.Wpf.HostBuilderExtensions;

/// <summary>Регистрирует представления WPF-клиента в контейнере приложения.</summary>
public static class AddViewsHostBuilderExtensions
{
    public static IHostBuilder AddViews(this IHostBuilder host)
    {
        host.ConfigureServices(services =>
        {
             services.AddSingleton<MainWindow>(provider => new MainWindow()
             {
                 DataContext = provider.GetRequiredService<MainWindowViewModel>()
             });
        });

        return host;
    }
}
