using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Services;
using EnergyGate.DeviceFactory.Abstractions;
using EnergyGate.DeviceFactory.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace EnergyGate.Clients.Common.HostBuilderExtensions;

public static class AddServicesHostBuilderExtensions
{
    public static IHostBuilder AddServices(this IHostBuilder host)
    {
        host.ConfigureServices(ConfigureServices);

        return host;
    }
    public static void ConfigureServices(IServiceCollection services)
    {
        services.AddScoped<IPollService, PollService>();

        // Регистрируем реализацию как один синглтон, затем сопоставляем интерфейс
        // и используем тот же экземпляр как хост-сервис.
        services.AddSingleton<TimeService>()
                .AddSingleton<ITimeService>(sp => sp.GetRequiredService<TimeService>());
              //  .AddHostedService(sp => sp.GetRequiredService<TimeService>());
    }
}
