using EnergyGate.Common.Options;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Services;
using EnergyGate.Core.DataAccess.Context;
using EnergyGate.Core.DataAccess.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using EnergyGate.Common.Abstractions;
using Serilog;
namespace EnergyGate.Clients.Common.HostBuilderExtensions;

/// <summary>Регистрирует рабочую и архивную базы, их контексты и сервисы данных.</summary>
public static class AddDbContextHostBuilderExtensions
{
    public static IHostBuilder AddDbContext(this IHostBuilder host)
    {
        host.ConfigureServices((context, services) =>        
           ConfigureDbContext(services, context.Configuration));

        return host;
    }
    public static void ConfigureDbContext(IServiceCollection services, IConfiguration config)
    {
        // Биндим AppOptions и DbConnectionOptions в IOptions для DI
        var appSection = config.GetSection(nameof(AppOptions));
        services.Configure<AppOptions>(appSection);
        var isDevelopment = appSection.GetValue<bool?>(nameof(AppOptions.Development)) ?? true;

        var dbSection = config.GetSection($"{nameof(DbConnectionOptions)}:{(isDevelopment ? "Development" : "Production")}");
        var dbOptions = dbSection.Get<DbConnectionOptions>() ?? new DbConnectionOptions();
        // Архив Steampower может находиться в отдельной БД с собственной кодировкой.
        var archiveDbOptions = config.GetSection(nameof(ArchiveDbOptions)).Get<ArchiveDbOptions>()
            ?? new ArchiveDbOptions();

        // Регистрация конфигурации/опций
        services.AddSingleton(dbOptions);
        services.AddSingleton(archiveDbOptions);

        services.AddSingleton<IVirtualPortService, VirtualPortService>();
        services.AddSingleton<IPointDataService, PointDataService>();
        services.AddSingleton<IArchiveDataService, ArchiveDataService>();
        services.AddScoped<IDevicesContext, DevicesContext>();
        services.AddScoped<IPointDataContext, PointDataContext>();

        // Создаём один LoggerFactory для EF, чтобы не писать в Console напрямую.
        var loggerFactory = LoggerFactory.Create(builder =>
        {
            builder.AddSerilog();
            
            builder.SetMinimumLevel(LogLevel.Debug);
        });

        // Вспомогательное локальное действие для конфигурации DbContextOptions
        void ConfigureDbOptions(DbContextOptionsBuilder options, string connectionString, ServerVersion serverVersion)
        {
            options.UseMySql(connectionString, serverVersion, mysqlOptions =>
            {
                mysqlOptions.MaxBatchSize(100);
                mysqlOptions.EnableRetryOnFailure(3, TimeSpan.FromSeconds(20), null);
            });

            options.UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking)
                   .UseLoggerFactory(loggerFactory)
                   .EnableDetailedErrors()
                   .EnableSensitiveDataLogging();
        }    

        var serverVersion = new MySqlServerVersion(dbOptions.ServerVersion);
        var archiveServerVersion = new MySqlServerVersion(archiveDbOptions.ServerVersion);
        services.AddPooledDbContextFactory<ArchivesContext>(options =>
        {
            ConfigureDbOptions(options, archiveDbOptions.GetConnectionString(), archiveServerVersion);
        });
        services.AddPooledDbContextFactory<DevicesContext>(options =>
        {
            ConfigureDbOptions(options, dbOptions.GetConnectionString(),serverVersion);
            // лог уровень можно регулировать через логгер-фабрику
        })
       .AddPooledDbContextFactory<PointDataContext>(options =>
       {
           ConfigureDbOptions(options, dbOptions.GetConnectionString(), serverVersion);
           // точечные настройки для PointDataContext
           options.ConfigureWarnings(b => b.Ignore(RelationalEventId.CommandExecuted));
       });
    }
}
