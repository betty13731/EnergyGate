using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Services;
using EnergyGate.DeviceFactory.Abstractions;
using EnergyGate.DeviceFactory.Services;
using EnergyGate.Common.Enums;
using EnergyGate.Common.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace EnergyGate.Clients.Common.HostBuilderExtensions;

public static class AddServicesHostBuilderExtensions
{
    public static IHostBuilder AddServices(this IHostBuilder host)
    {
        host.ConfigureServices((context, services) => ConfigureServices(services, context.Configuration));

        return host;
    }
    public static void ConfigureServices(IServiceCollection services, IConfiguration? configuration = null)
    {
       // services.AddScoped<IPollService, PollService>();
        services.AddScoped<IPollService, ReliablePollService>();

        var deviceDataOptions = configuration?.GetSection("DeviceData").Get<DeviceDataOptions>() ?? new();
        if (!Enum.IsDefined(deviceDataOptions.Mode))
            throw new InvalidOperationException($"Unsupported device data mode: {deviceDataOptions.Mode}.");

        services.AddSingleton(deviceDataOptions);
        switch (deviceDataOptions.Mode)
        {
            case DeviceDataMode.Direct:
                services.AddSingleton<IDeviceDataGateway, DirectDeviceDataGateway>();
                break;
            case DeviceDataMode.WebApi:
                services.AddSingleton<IDeviceDataGateway, WebApiDeviceDataGatewayStub>();
                break;
        }

        // Регистрируем реализацию как один синглтон, затем сопоставляем интерфейс
        // и используем тот же экземпляр как хост-сервис.
        services.AddSingleton<TimeService>()
                .AddSingleton<ITimeService>(sp => sp.GetRequiredService<TimeService>());
              //  .AddHostedService(sp => sp.GetRequiredService<TimeService>());
    }
}
