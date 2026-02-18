using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using EnergyGate.Common.Options;
using Serilog;
using Serilog.Events;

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
        // Привязка опций в DI для возможного использования в приложении
        services.Configure<LoggerOptions>(config.GetSection(nameof(LoggerOptions)));
        // Безопасно читаем опции с запасным значением
        var options = config.GetSection(nameof(LoggerOptions)).Get<LoggerOptions>() ?? new LoggerOptions();

        // Значения по умолчанию при отсутствии полей в конфиге
        var logFile = string.IsNullOrWhiteSpace(options.LogFileUrl) ? "logs/log-.txt" : options.LogFileUrl;
        var outputTemplate = string.IsNullOrWhiteSpace(options.OutputTemplate) ? "[{Timestamp:yyyy-MM-dd HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}" : options.OutputTemplate;
        var retainedFiles = options.RetainedFileCountLimit;
        var rollingInterval = ParseRollingInterval(options.FileRollingInterval);

        try
        {
            var loggerCfg = new LoggerConfiguration()
               .Enrich.FromLogContext()
               .MinimumLevel.Is(MapLogLevel(options.MinimumLevel));

            // Применяем переопределения уровня для отдельных пространств имён
            if (options.MinimumLevelOverrides != null)
            {
                foreach (var kv in options.MinimumLevelOverrides)
                {
                    if (!string.IsNullOrWhiteSpace(kv.Key))
                    {
                        loggerCfg = loggerCfg.MinimumLevel.Override(kv.Key, MapLogLevel(kv.Value));
                    }
                }
            }

            // Консольный sink
            if (options.EnableConsole)
            {
                loggerCfg = loggerCfg.WriteTo.Console(outputTemplate: outputTemplate);
            }

            // Файловый sink (обычный или асинхронный)
            if (options.EnableFile)
            {
                if (options.UseAsyncFile)
                {
                    // Попытка использовать Async wrapper (требует Serilog.Sinks.Async)
                    try
                    {
                        loggerCfg = loggerCfg.WriteTo.Async(a => a.File(
                            path: logFile,
                            rollingInterval: rollingInterval,
                            retainedFileCountLimit: retainedFiles,
                            outputTemplate: outputTemplate));
                    }
                    catch
                    {
                        // Если async sink недоступен, падаем на синхронный файл
                        loggerCfg = loggerCfg.WriteTo.File(
                            path: logFile,
                            rollingInterval: rollingInterval,
                            retainedFileCountLimit: retainedFiles,
                            outputTemplate: outputTemplate);
                    }
                }
                else
                {
                    loggerCfg = loggerCfg.WriteTo.File(
                        path: logFile,
                        rollingInterval: rollingInterval,
                        retainedFileCountLimit: retainedFiles,
                        outputTemplate: outputTemplate);
                }
            }

            Log.Logger = loggerCfg.CreateLogger();

            // Регистрируем Serilog как провайдер логирования и при необходимости сохраняем консольный провайдер
            services.AddLogging(loggingBuilder =>
            {
                loggingBuilder.ClearProviders();
                loggingBuilder.AddSerilog(dispose: true);

                // Регистрируем Microsoft console provider если включено (оставляет форматирование default)
                if (options.EnableConsole)
                {
                    loggingBuilder.AddSimpleConsole();
                }

                // Устанавливаем минимальный уровень для Microsoft.Extensions.Logging (чтобы фильтрация работала корректно)
                loggingBuilder.SetMinimumLevel(options.MinimumLevel);
            });
        }
        catch (Exception ex)
        {
            // Если настройка Serilog провалилась — не ломаем приложение, регистрируем минимальное логирование
            Console.Error.WriteLine($"[Warning] Инициализация логгера не удалась: {ex.Message}. Будет использовано базовое логирование.");
            services.AddLogging(loggingBuilder =>
                loggingBuilder.ClearProviders()
                              .AddSimpleConsole()
                              .SetMinimumLevel(Microsoft.Extensions.Logging.LogLevel.Information));
        }

        // Гарантированно сбрасываем Serilog при останове хоста
        services.AddSingleton<IHostedService, SerilogFlushOnStopHostedService>();
    }

    private static RollingInterval ParseRollingInterval(string? interval)
    {
        if (string.IsNullOrWhiteSpace(interval))
            return RollingInterval.Day;

        return Enum.TryParse<RollingInterval>(interval, ignoreCase: true, out var ri) ? ri : RollingInterval.Day;
    }

    private static LogEventLevel MapLogLevel(LogLevel level)
        => level switch
        {
            Microsoft.Extensions.Logging.LogLevel.Trace => LogEventLevel.Verbose,
            Microsoft.Extensions.Logging.LogLevel.Debug => LogEventLevel.Debug,
            Microsoft.Extensions.Logging.LogLevel.Information => LogEventLevel.Information,
            Microsoft.Extensions.Logging.LogLevel.Warning => LogEventLevel.Warning,
            Microsoft.Extensions.Logging.LogLevel.Error => LogEventLevel.Error,
            Microsoft.Extensions.Logging.LogLevel.Critical => LogEventLevel.Fatal,
            Microsoft.Extensions.Logging.LogLevel.None => LogEventLevel.Fatal,
            _ => LogEventLevel.Information,
        };

    // Небольшой hosted service, который вызовет CloseAndFlush при останове приложения
    private sealed class SerilogFlushOnStopHostedService : IHostedService
    {
        public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task StopAsync(CancellationToken cancellationToken)
        {
            try
            {
                Log.CloseAndFlush();
            }
            catch
            {
                // Игнорируем ошибки при закрытии логгера, чтобы не прерывать процедуру остановки приложения
            }

            return Task.CompletedTask;
        }
    }
}
