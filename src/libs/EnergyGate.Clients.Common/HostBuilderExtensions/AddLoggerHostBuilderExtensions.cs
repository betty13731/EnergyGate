using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using EnergyGate.Common.Options;
using EnergyGate.Common.Logging;

namespace EnergyGate.Clients.Common.HostBuilderExtensions;

public static class AddLoggerHostBuilderExtensions
{
    public static IHostBuilder AddLogger(this IHostBuilder host)
    {
        host.ConfigureServices((context, services) =>           
            ConfigureLogger(services, context.Configuration));

        return host;
    }

    public static void ConfigureLogger(IServiceCollection services, IConfiguration config)
    {
        IConfigurationSection loggerSection = config.GetSection(nameof(LoggerOptions));
        services.Configure<LoggerOptions>(loggerSection);
        var options = loggerSection.Get<LoggerOptions>() ?? new LoggerOptions();

        services.AddLogging(loggingBuilder =>
        {
            loggingBuilder.ClearProviders();
            loggingBuilder.SetMinimumLevel(options.MinimumLevel);
            if (options.MinimumLevelOverrides is not null)
            {
                foreach (var levelOverride in options.MinimumLevelOverrides)
                    loggingBuilder.AddFilter(levelOverride.Key, levelOverride.Value);
            }
            loggingBuilder.AddProvider(new RollingFileLoggerProvider(options));
        });
    }
}
