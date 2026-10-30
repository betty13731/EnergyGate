using EnergyGate.Apps.Wpf.Client.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using EnergyGate.Clients.Common.ViewModels;
namespace EnergyGate.Apps.Wpf.HostBuilderExtensions;

/// <summary>Регистрирует ViewModel WPF-клиента в контейнере приложения.</summary>
public static class AddViewModelsHostBuilderExtensions
{
    public static IHostBuilder AddViewModels(this IHostBuilder host)
    {
        host.ConfigureServices(services =>
        {
            services.AddTransient<NotifyIconViewModel>();
            services.AddSingleton<MainWindowViewModel>();
        });

        return host;
    }
}
