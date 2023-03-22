using EnergyGate.Common.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using EnergyGate.EntityFramework.Abstractions;
using EnergyGate.EntityFramework;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EnergyGate.Configurations;

public static class DbConfiguration
{
    public static void ConfigureDbContexts(IServiceCollection services, IConfiguration config)
    {
        var dbOptions = config.GetSection($"{nameof(DbConnectionOptions)}").Get<DbConnectionOptions>();

        services.AddSingleton<DbConnectionOptions>(dbOptions);
        services.AddDbContext<DevicesContext>(options => {
            options.UseMySql(dbOptions?.GetConnectionString(), new MySqlServerVersion(new Version(5, 7, 33)),
                 mysqlOptions => {
                     mysqlOptions.MaxBatchSize(100);
                     mysqlOptions.EnableRetryOnFailure(3, TimeSpan.FromSeconds(5), null);

                 })
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking)
           .LogTo(Console.WriteLine, LogLevel.Error)
           //.EnableSensitiveDataLogging()
           .EnableDetailedErrors();
        })
        .AddScoped<IDevicesContext, DevicesContext>()
        .AddScoped<IDevicesQueries, DevicesQueries>()
        .AddScoped<IPointDbHelper, PointDbHelper>()
        .AddScoped<IPointDataContext, PointDataContext>()
        .AddPooledDbContextFactory<PointDataContext>(options => {
            options.UseMySql(dbOptions?.GetConnectionString(), new MySqlServerVersion(new Version(5, 7, 33)),
                 mysqlOptions => {
                     mysqlOptions.MaxBatchSize(100);
                     mysqlOptions.EnableRetryOnFailure(3, TimeSpan.FromSeconds(5), null);

                 })
           .LogTo(Console.WriteLine, LogLevel.Error)
           //  .EnableSensitiveDataLogging()
           .EnableDetailedErrors();
        });

      //  services.AddScoped<PointDataScopedFactory>();
      // services.AddScoped(sp => sp.GetRequiredService<PointDataScopedFactory>().CreateDbContext());
    }
}
