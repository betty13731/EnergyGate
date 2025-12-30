using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Services;
using EnergyGate.DeviceFactory.Abstractions;
using EnergyGate.DeviceFactory.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace EnergyGate.Apps.HostBuilderExtensions;

public static class AddServicesHostBuilderExtensions
{
    public static IHostBuilder AddServices(this IHostBuilder host)
    {
        host.ConfigureServices(services =>
        {
            services.AddScoped<IPollService, PollService>()
             .AddSingleton<ITimeService, TimeService>()
             .AddHostedService<TimeService>();
        });

        return host;
    }
}
