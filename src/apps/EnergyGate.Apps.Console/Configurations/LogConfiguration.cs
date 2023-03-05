using Serilog;
using EnergyGate.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EnergyGate.Configurations;

public static class LogConfiguration
{
    public static void ConfigureLogger(IServiceCollection services, IConfiguration config)
    {
        var options = config.GetSection($"{nameof(LoggerOptions)}").Get<LoggerOptions>();

        Log.Logger = new LoggerConfiguration()
           .Enrich.FromLogContext()
           .WriteTo.Console(restrictedToMinimumLevel:Serilog.Events.LogEventLevel.Debug)
        //   .WriteTo.Async(a => a.File(options.LogFileUrl, rollingInterval: RollingInterval.Day), blockWhenFull: true)
           .WriteTo.File(options?.LogFileUrl?? "logs/log-.txt",restrictedToMinimumLevel:Serilog.Events.LogEventLevel.Error, rollingInterval: RollingInterval.Day)
           .CreateLogger();

        services.AddLogging(loggingBuilder =>
            loggingBuilder.AddSerilog(dispose: true));
    }
}
