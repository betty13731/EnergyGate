using EnergyGate.Common.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using EnergyGate.Core.DataAccess.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using EnergyGate.Core.DataAccess.Context;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Services;
using EnergyGate.DeviceFactory.Abstractions;
using EnergyGate.DeviceFactory.Services;
namespace EnergyGate.Configurations;

public static class DbConfiguration
{
    public static void ConfigureDbContexts(IServiceCollection services, IConfiguration config)
    {
        var dbOptions = config.GetSection($"{nameof(DbConnectionOptions)}").Get<DbConnectionOptions>();
        services.AddSingleton<DbConnectionOptions>(dbOptions)
        .AddScoped<IVirtualPortService, VirtualPortService>()
        .AddScoped<IDevicesContext, DevicesContext>()
        .AddScoped<IPointDataService, PointDataService>()
        .AddScoped<IPointDataContext, PointDataContext>()
        .AddPooledDbContextFactory<DevicesContext>(options =>
        {
            options.UseMySql(dbOptions?.GetConnectionString(), new MySqlServerVersion(new Version(5, 7, 33)),
                 mysqlOptions =>
                 {
                     mysqlOptions.MaxBatchSize(100);
                     mysqlOptions.EnableRetryOnFailure(3, TimeSpan.FromSeconds(5), null);

                 })
           .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking)
           .LogTo(Console.WriteLine, LogLevel.Error)
           .EnableSensitiveDataLogging()
           .EnableDetailedErrors();
        })
        .AddPooledDbContextFactory<PointDataContext>(options =>
        {
            options.UseMySql(dbOptions?.GetConnectionString(), new MySqlServerVersion(new Version(5, 7, 33)),
                 mysqlOptions =>
                 {
                     mysqlOptions.MaxBatchSize(100);
                     mysqlOptions.EnableRetryOnFailure(3, TimeSpan.FromSeconds(5), null);
                 })
           .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking)
           .LogTo(Console.WriteLine, LogLevel.Error)
           .EnableSensitiveDataLogging()
           .EnableDetailedErrors();
        });
        //  services.AddScoped<PointDataScopedFactory>();
        // services.AddScoped(sp => sp.GetRequiredService<PointDataScopedFactory>().CreateDbContext());
    }
}
