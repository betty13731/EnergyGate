using EnergyGate.Common.Options;
using EnergyGate.Common.Enums;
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
        // Биндим AppOptions и DbConnectionOptions в IOptions для DI
        var appSection = config.GetSection(nameof(AppOptions));
        services.Configure<AppOptions>(appSection);
        var isDevelopment = appSection.GetValue<bool?>(nameof(AppOptions.Development)) ?? true;

        var dbSection = config.GetSection($"{nameof(DbConnectionOptions)}:{(isDevelopment ? "Development" : "Production")}");
        var dbOptions = dbSection.Get<DbConnectionOptions>() ?? new DbConnectionOptions();
        var archiveSection = config.GetSection($"{nameof(ArchiveDbOptions)}:{(isDevelopment ? "Development" : "Production")}");
        var archiveDbOptions = archiveSection.Get<ArchiveDbOptions>() ?? new ArchiveDbOptions();
         
        if (!isDevelopment)
            archiveSection.Bind(archiveDbOptions);

        // Регистрация конфигурации/опций
        services.AddSingleton(dbOptions);
        services.AddSingleton(archiveDbOptions);

        services.AddSingleton<IVirtualPortService, VirtualPortService>();
        services.AddSingleton<IPointDataService, PointDataService>();
        services.AddSingleton<IArchiveDataService, ArchiveDataService>();
        services.AddScoped<IDevicesContext, DevicesContext>();
        services.AddScoped<IPointDataContext, PointDataContext>();

        void ConfigureDbOptions(DbContextOptionsBuilder options, string connectionString, ServerVersion serverVersion, ILoggerFactory loggerFactory)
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
        services.AddPooledDbContextFactory<ArchivesContext>((serviceProvider, options) =>
        {
            ConfigureDbOptions(options, archiveDbOptions.GetConnectionString(), archiveServerVersion, serviceProvider.GetRequiredService<ILoggerFactory>());
        });
        services.AddPooledDbContextFactory<DevicesContext>((serviceProvider, options) =>
        {
            ConfigureDbOptions(options, dbOptions.GetConnectionString(), serverVersion, serviceProvider.GetRequiredService<ILoggerFactory>());
            // лог уровень можно регулировать через логгер-фабрику
        })
       .AddPooledDbContextFactory<PointDataContext>((serviceProvider, options) =>
       {
            ConfigureDbOptions(options, dbOptions.GetConnectionString(), serverVersion, serviceProvider.GetRequiredService<ILoggerFactory>());
           // точечные настройки для PointDataContext
           options.ConfigureWarnings(b => b.Ignore(RelationalEventId.CommandExecuted));
       });
    }
}
