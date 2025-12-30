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
namespace EnergyGate.Apps.HostBuilderExtensions;

public static class AddDbContextHostBuilderExtensions
{
    public static IHostBuilder AddDbContext(this IHostBuilder host)
    {
        host.ConfigureServices((context, services) =>
        {
            var _appOptions = context.Configuration.GetSection($"{nameof(AppOptions)}").Get<AppOptions>();
            var _isDevelopment = _appOptions?.Development ?? true;
            var dbOptions = context.Configuration.GetSection($"{nameof(DbConnectionOptions)}:" + $"{(_isDevelopment ? "Development" : "Production")}").Get<DbConnectionOptions>();

            services.AddSingleton(dbOptions)
            .AddScoped<IVirtualPortService, VirtualPortService>()
            .AddScoped<IDevicesContext, DevicesContext>()
            .AddScoped<IPointDataService, PointDataService>()
            .AddScoped<IPointDataContext, PointDataContext>()
            .AddPooledDbContextFactory<DevicesContext>(options =>
            {
                options.UseMySql(dbOptions?.GetConnectionString(), new MySqlServerVersion(_isDevelopment ? new Version(8,0,32):new Version(5, 7, 33)),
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
                options.UseMySql(dbOptions?.GetConnectionString(), new MySqlServerVersion(_isDevelopment ? new Version(8, 0, 32) : new Version(5, 7, 33)),
                     mysqlOptions =>
                     {
                         mysqlOptions.MaxBatchSize(100);
                         mysqlOptions.EnableRetryOnFailure(3, TimeSpan.FromSeconds(5), null);
                     })
               .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking)
               .ConfigureWarnings(b => b.Ignore(RelationalEventId.CommandExecuted))
               .LogTo(Console.WriteLine, minimumLevel: LogLevel.Information)
             //  .EnableSensitiveDataLogging()
               .EnableDetailedErrors();
            });
        });

        return host;
    }
}
