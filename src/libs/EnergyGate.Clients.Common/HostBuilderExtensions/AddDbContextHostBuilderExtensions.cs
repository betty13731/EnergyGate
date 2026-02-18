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
using MySql.EntityFrameworkCore;
namespace EnergyGate.Clients.Common.HostBuilderExtensions;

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
        var dbOptions = dbSection.Get<DbConnectionOptions>()
            ?? throw new InvalidOperationException($"Configuration section '{dbSection.Path}' is missing or malformed.");

        // Регистрация конфигурации/опций
        services.AddSingleton<IDbOptions>(dbOptions);

        services.AddScoped<IVirtualPortService, VirtualPortService>();
        services.AddScoped<IDevicesContext, DevicesContext>();
        services.AddScoped<IPointDataService, PointDataService>();
        services.AddScoped<IPointDataContext, PointDataContext>();

        // Создаём один LoggerFactory для EF, чтобы не писать в Console напрямую.
        var loggerFactory = LoggerFactory.Create(builder =>
        {
            builder.AddConsole();
            
            builder.SetMinimumLevel(LogLevel.Debug);
        });

        // Вспомогательное локальное действие для конфигурации DbContextOptions
        void ConfigureDbOptions(DbContextOptionsBuilder options, string connectionString)
        {
            options.UseMySQL(connectionString, mysqlOptions =>
            {
                mysqlOptions.MaxBatchSize(100);
                mysqlOptions.EnableRetryOnFailure(3, TimeSpan.FromSeconds(5), null);
            });

            options.UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking)
                   .UseLoggerFactory(loggerFactory)
                   .EnableDetailedErrors()
                   .EnableSensitiveDataLogging();
        }

    //    var serverVersion = new MySqlServerVersion(isDevelopment ? new Version(8, 0, 32) : new Version(5, 7, 33));
        services.AddPooledDbContextFactory<DevicesContext>(options =>
        {
        ConfigureDbOptions(options, dbOptions.GetConnectionString());//, serverVersion);
            // лог уровень можно регулировать через логгер-фабрику
        })
       .AddPooledDbContextFactory<PointDataContext>(options =>
       {
           ConfigureDbOptions(options, dbOptions.GetConnectionString());
           // точечные настройки для PointDataContext
           options.ConfigureWarnings(b => b.Ignore(RelationalEventId.CommandExecuted));
       });
    }
}