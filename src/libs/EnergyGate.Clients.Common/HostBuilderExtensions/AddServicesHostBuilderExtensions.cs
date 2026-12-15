using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.HostBuilderExtensions.Steampower;
using EnergyGate.Clients.Common.Services;
using EnergyGate.DeviceFactory.Abstractions;
using EnergyGate.DeviceFactory.Services;
using EnergyGate.Common.Enums;
using EnergyGate.Common.Options;
using EnergyGate.Core.BusinessLogic.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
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
        services.AddScoped<IPollService, PollService>();

        var deviceDataOptions = ConfigureClientDataGateway(services, configuration);
        if (deviceDataOptions.Mode == DeviceDataMode.Direct)
            ServicesRegistrationExtensions.ConfigureSteampowerServices(services, configuration);

        // Регистрируем реализацию как один синглтон, затем сопоставляем интерфейс
        // и используем тот же экземпляр как хост-сервис.
        services.AddSingleton<TimeService>()
                .AddSingleton<ITimeService>(sp => sp.GetRequiredService<TimeService>());
              //  .AddHostedService(sp => sp.GetRequiredService<TimeService>());
    }

    public static DeviceDataOptions ConfigureClientDataGateway(IServiceCollection services, IConfiguration? configuration = null)
    {
        var deviceDataOptions = configuration?.GetSection("DeviceData").Get<DeviceDataOptions>() ?? new();
        if (!Enum.IsDefined(deviceDataOptions.Mode))
            throw new InvalidOperationException($"Unsupported device data mode: {deviceDataOptions.Mode}.");

        var registeredOptions = services
            .FirstOrDefault(descriptor => descriptor.ServiceType == typeof(DeviceDataOptions))?
            .ImplementationInstance as DeviceDataOptions;
        if (registeredOptions is not null && registeredOptions.Mode != deviceDataOptions.Mode)
            throw new InvalidOperationException("All client gateway registrations must use the same DeviceData:Mode.");

        services.TryAddSingleton(deviceDataOptions);
        if (deviceDataOptions.Mode == DeviceDataMode.Direct)
        {
            services.TryAddSingleton<IDeviceDataGateway, DirectDeviceDataGateway>();
            services.TryAddSingleton<IDataGateway, DirectDataGateway>();
        }
        else
        {
            var configuredUrl = configuration?["WebService:BaseUrl"] ?? "http://127.0.0.1:5080";
            if (!Uri.TryCreate(configuredUrl, UriKind.Absolute, out var url)
                || url.Scheme is not ("http" or "https")
                || url.UserInfo.Length > 0 || url.Query.Length > 0 || url.Fragment.Length > 0)
                throw new InvalidOperationException("WebService:BaseUrl must be an absolute HTTP or HTTPS URL without credentials, query, or fragment.");

            var timeoutSeconds = configuration?.GetValue("WebService:TimeoutSeconds", 30) ?? 30;
            if (timeoutSeconds <= 0 || timeoutSeconds > int.MaxValue / 1000)
                throw new InvalidOperationException("WebService:TimeoutSeconds must be a positive HTTP timeout in seconds.");

            services.TryAddSingleton(_ => new HttpClient(new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                PooledConnectionLifetime = TimeSpan.FromMinutes(5)
            })
            {
                BaseAddress = new Uri(url.AbsoluteUri.TrimEnd('/') + "/"),
                Timeout = TimeSpan.FromSeconds(timeoutSeconds)
            });
            services.TryAddSingleton<HttpDataGateway>();
            services.TryAddSingleton<IDeviceDataGateway>(sp => sp.GetRequiredService<HttpDataGateway>());
            services.TryAddSingleton<IDataGateway>(sp => sp.GetRequiredService<HttpDataGateway>());
            services.TryAddSingleton<ISteampowerCalculationWorkflowService>(sp => sp.GetRequiredService<HttpDataGateway>());
        }

        return deviceDataOptions;
    }
}
