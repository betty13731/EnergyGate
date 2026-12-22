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

        var dataOptions = ConfigureClientDataGateway(services, configuration);
        if (dataOptions.Mode == DataMode.Direct)
            ServicesRegistrationExtensions.ConfigureSteampowerServices(services, configuration);

        // Регистрируем реализацию как один синглтон, затем сопоставляем интерфейс
        // и используем тот же экземпляр как хост-сервис.
        services.AddSingleton<TimeService>()
                .AddSingleton<ITimeService>(sp => sp.GetRequiredService<TimeService>());
              //  .AddHostedService(sp => sp.GetRequiredService<TimeService>());
    }

    public static DataOptions ConfigureClientDataGateway(IServiceCollection services, IConfiguration? configuration = null)
    {
        var dataOptions = configuration?.GetSection("Data").Get<DataOptions>() ?? new();
        if (!Enum.IsDefined(dataOptions.Mode))
            throw new InvalidOperationException($"Unsupported device data mode: {dataOptions.Mode}.");

        var registeredOptions = services
            .FirstOrDefault(descriptor => descriptor.ServiceType == typeof(DataOptions))?
            .ImplementationInstance as DataOptions;
        if (registeredOptions is not null && registeredOptions.Mode != dataOptions.Mode)
            throw new InvalidOperationException("All client gateway registrations must use the same Data:Mode.");

        services.TryAddSingleton(dataOptions);
        if (dataOptions.Mode == DataMode.Direct)
        {
            services.TryAddSingleton<IPollingDataGateway, DirectPollingDataGateway>();
            services.TryAddSingleton<IDataGateway, DirectDataGateway>();
        }
        else
        {
            var development = configuration?.GetValue<bool>("AppOptions:Development") == true;
            var developmentPort = development ? configuration!.GetValue("WebService:DevelopmentPort", 8088) : 8088;
            var configuredUrl = configuration?["WebService:BaseUrl"] ??
                (development ? $"http://127.0.0.1:{developmentPort}" : "http://127.0.0.1:5080");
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
            services.TryAddSingleton(sp =>
            {
                var client = sp.GetRequiredService<HttpClient>();
                return new HttpDataGateway(client)
                {
                    Startup = development && url.IsLoopback && url.Port == developmentPort && url.Scheme == "http"
                        && url.AbsolutePath == "/" && client.BaseAddress == url
                        ? StartDevelopmentWebServiceAsync(client, configuration!)
                        : Task.CompletedTask
                };
            });
            services.TryAddSingleton<IPollingDataGateway>(sp => sp.GetRequiredService<HttpDataGateway>());
            services.TryAddSingleton<IDataGateway>(sp => sp.GetRequiredService<HttpDataGateway>());
            services.TryAddSingleton<ISteampowerCalculationWorkflowService>(sp => sp.GetRequiredService<HttpDataGateway>());
        }

        return dataOptions;
    }

    private static async Task StartDevelopmentWebServiceAsync(HttpClient client, IConfiguration configuration)
    {
        async Task<bool> IsReadyAsync()
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            try
            {
                using var response = await client.GetAsync("api/health", timeout.Token).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode) return false;
                using var json = System.Text.Json.JsonDocument.Parse(
                    await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false));
                return json.RootElement.GetProperty("service").GetString() == "EnergyGate.WebService"
                    && json.RootElement.GetProperty("status").GetString() == "ok";
            }
            catch (HttpRequestException) { return false; }
            catch (OperationCanceledException) { return false; }
        }

        if (await IsReadyAsync().ConfigureAwait(false)) return;

        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "EnergyGate.sln")))
            directory = directory.Parent;
        if (directory == null)
            throw new InvalidOperationException("Для автозапуска Docker запустите клиент из сборки репозитория EnergyGate.");

        var start = new System.Diagnostics.ProcessStartInfo
        {
            FileName = "docker",
            WorkingDirectory = directory.FullName,
            ArgumentList = { "compose", "-f", "docker/webservice/compose.yml", "up", "-d" },
            UseShellExecute = false,
            CreateNoWindow = true
        };
        var port = client.BaseAddress!.Port;
        start.Environment["ENERGYGATE_HTTP_PORT"] = port.ToString();
        start.Environment["ENERGYGATE_ARCHIVE_DATABASE"] =
            configuration["ArchiveDbOptions:Development:Database"] is { Length: > 0 } database ? database : "askpe";
        if (port != 8088)
            start.Environment["COMPOSE_PROJECT_NAME"] = $"webservice-{port}";

        var local = configuration.GetSection("DbConnectionOptions:Development").Exists()
            ? configuration
            : new ConfigurationBuilder().SetBasePath(directory.FullName)
                .AddJsonFile("src/apps/Steampower.Settings/appsettings.Local.json", optional: true).Build();
        void SetCredential(string name, string key)
        {
            if ((!start.Environment.TryGetValue(name, out var value) || string.IsNullOrEmpty(value))
                && !string.IsNullOrEmpty(local[key]))
                start.Environment[name] = local[key];
        }
        SetCredential("ENERGYGATE_DB_USER", "DbConnectionOptions:Development:User");
        SetCredential("ENERGYGATE_DB_PASSWORD", "DbConnectionOptions:Development:Password");
        SetCredential("ENERGYGATE_ARCHIVE_USER", "ArchiveDbOptions:Development:User");
        SetCredential("ENERGYGATE_ARCHIVE_PASSWORD", "ArchiveDbOptions:Development:Password");
        using var process = System.Diagnostics.Process.Start(start)
            ?? throw new InvalidOperationException("Не удалось запустить Docker Compose.");
        await process.WaitForExitAsync().ConfigureAwait(false);
        if (process.ExitCode != 0)
            throw new InvalidOperationException($"Ошибка запуска Docker Compose ({process.ExitCode}). Проверьте Docker и docker/webservice/compose.yml.");

        for (var attempt = 0; attempt < 40; attempt++)
        {
            if (await IsReadyAsync().ConfigureAwait(false)) return;
            await Task.Delay(500).ConfigureAwait(false);
        }
        throw new TimeoutException("WebService не ответил на /api/health после запуска Docker.");
    }
}
