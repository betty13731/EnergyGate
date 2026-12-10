using EnergyGate.Common.Enums;
using EnergyGate.Common.Options;
using EnergyGate.Core.BusinessLogic.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace EnergyGate.Clients.Common.HostBuilderExtensions;

/// <summary>Регистрирует рабочую и архивную базы, их контексты и сервисы данных.</summary>
public static class AddDbContextHostBuilderExtensions
{
    public static IHostBuilder AddDbContext(this IHostBuilder host)
    {
        host.ConfigureServices((context, services) =>
        {
            var mode = context.Configuration.GetSection("DeviceData").Get<DeviceDataOptions>()?.Mode ?? DeviceDataMode.Direct;
            if (mode == DeviceDataMode.Direct)
                ConfigureDbContext(services, context.Configuration);
        });

        return host;
    }
    public static void ConfigureDbContext(IServiceCollection services, IConfiguration config)
    {
        services.AddEnergyGateDataServices(config);
    }
}
