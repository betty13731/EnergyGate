using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace EnergyGate.Clients.Common.HostBuilderExtensions;

public static class AddConfigurationHostBuilderExtensions
{
    public static IHostBuilder AddConfiguration(this IHostBuilder host)
    {
        host.ConfigureAppConfiguration((_, configuration) => ConfigureApp(configuration));

        return host;
    }
    public static void ConfigureApp(IConfigurationBuilder config)
    {        // Устанавливаем базовый путь — важно для сценариев windows service/daemon/container
        var resolvedBasePath = AppContext.BaseDirectory;
        try
        {
            config.SetBasePath(resolvedBasePath);
        }
        catch
        {
            // SetBasePath может бросать на некоторых платформах — не фатализируем конфигурацию
        }

        // Базовый файл конфигурации
        config.AddJsonFile("appsettings.json", optional: true, reloadOnChange: true);
        config.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);

        // Переменные окружения
        config.AddEnvironmentVariables();
    }
}

