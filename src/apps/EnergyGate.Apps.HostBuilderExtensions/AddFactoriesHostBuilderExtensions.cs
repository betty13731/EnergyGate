using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using EnergyGate.DeviceFactory.Implementation.Command;
using EnergyGate.DeviceFactory.Implementation.Factory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace EnergyGate.Apps.HostBuilderExtensions;

public static class AddFactoriesHostBuilderExtensions
{
    public static IHostBuilder AddFactories(this IHostBuilder host)
    {
        host.ConfigureServices(services =>
        {
            services.AddScoped<EnergyDeviceFactory>()
            .AddScoped<AccPointFactory>()
            .AddScoped<PCommandFactory>()
            .AddSingleton<IPCommands, Mercury201Commands>()
            .AddSingleton<IPCommands, Mercury230Commands>()
            .AddSingleton<IPCommands, Mercury234Commands>()
            .AddSingleton<IPCommands, SetPschCommands>();
        });

        return host;
    }
}
