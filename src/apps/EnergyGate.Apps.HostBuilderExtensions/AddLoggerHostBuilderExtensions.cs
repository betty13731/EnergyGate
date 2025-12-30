using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using EnergyGate.Common.Options;
using Serilog;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace EnergyGate.Apps.HostBuilderExtensions;

public static class AddLoggerHostBuilderExtensions
{
    public static IHostBuilder AddLogger(this IHostBuilder host)
    {
        host.ConfigureServices((context, services) =>
        {
            var options = context.Configuration.GetSection($"{nameof(LoggerOptions)}").Get<LoggerOptions>();

            Log.Logger = new LoggerConfiguration()
               .Enrich.FromLogContext()
               //  .WriteTo.Console(restrictedToMinimumLevel:Serilog.Events.LogEventLevel.Error)
               //   .WriteTo.Async(a => a.File(options.LogFileUrl, rollingInterval: RollingInterval.Day), blockWhenFull: true)
               .WriteTo.File(options?.LogFileUrl ?? "logs/log-.txt", restrictedToMinimumLevel: Serilog.Events.LogEventLevel.Information, rollingInterval: RollingInterval.Day)
               //  .WriteTo.SQLite(sqliteDbPath: "logs.db", restrictedToMinimumLevel: Serilog.Events.LogEventLevel.Information,batchSize:100)
               .CreateLogger();
            //  Serilog.Debugging.SelfLog.Enable(msg => Console.WriteLine(msg));
            services.AddLogging(loggingBuilder =>
                loggingBuilder.AddSerilog(dispose: true)
                .AddSimpleConsole());
        });

        return host;
    }
}
