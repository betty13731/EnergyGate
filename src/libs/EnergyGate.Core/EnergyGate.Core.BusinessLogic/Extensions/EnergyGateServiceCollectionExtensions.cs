using AutoMapper;
using EnergyGate.Common.Options;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Mappings;
using EnergyGate.Core.BusinessLogic.Services;
using EnergyGate.Core.DataAccess.Context;
using EnergyGate.Core.DataAccess.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EnergyGate.Core.BusinessLogic.Extensions;

public static class EnergyGateServiceCollectionExtensions
{
    public static IServiceCollection AddEnergyGateCoreServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddEnergyGateDataServices(configuration);
        services.AddEnergyGateAutoMapper();
        services.AddEnergyGateSteampowerServices(configuration);
        return services;
    }

    public static IServiceCollection AddEnergyGateDataServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var appSection = configuration.GetSection(nameof(AppOptions));
        services.Configure<AppOptions>(appSection);
        var isDevelopment = appSection.GetValue<bool?>(nameof(AppOptions.Development)) ?? true;

        var dbSection = configuration.GetSection($"{nameof(DbConnectionOptions)}:{(isDevelopment ? "Development" : "Production")}");
        var dbOptions = dbSection.Get<DbConnectionOptions>() ?? new DbConnectionOptions();
        var archiveSection = configuration.GetSection($"{nameof(ArchiveDbOptions)}:{(isDevelopment ? "Development" : "Production")}");
        var archiveDbOptions = archiveSection.Get<ArchiveDbOptions>() ?? new ArchiveDbOptions();

        if (!isDevelopment)
            archiveSection.Bind(archiveDbOptions);

        services.AddSingleton(dbOptions);
        services.AddSingleton(archiveDbOptions);
        services.AddSingleton<IVirtualPortService, VirtualPortService>();
        services.AddSingleton<IPointDataService, PointDataService>();
        services.AddSingleton<IArchiveDataService, ArchiveDataService>();
        services.AddScoped<IDevicesContext, DevicesContext>();
        services.AddScoped<IPointDataContext, PointDataContext>();

        void ConfigureDbOptions(
            DbContextOptionsBuilder options,
            string connectionString,
            ServerVersion serverVersion,
            ILoggerFactory loggerFactory)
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
        });
        services.AddPooledDbContextFactory<PointDataContext>((serviceProvider, options) =>
        {
            ConfigureDbOptions(options, dbOptions.GetConnectionString(), serverVersion, serviceProvider.GetRequiredService<ILoggerFactory>());
            options.ConfigureWarnings(builder => builder.Ignore(RelationalEventId.CommandExecuted));
        });

        return services;
    }

    public static IServiceCollection AddEnergyGateSteampowerServices(
        this IServiceCollection services,
        IConfiguration? configuration = null)
    {
        var dbProvider = configuration?["CalculationCache:DbProvider"] ?? "SQLite";
        services.TryAddSingleton<ISteampowerCalculationCache>(dbProvider.Trim().ToLowerInvariant() switch
        {
            "sqlite" => _ => new SqliteSteampowerCalculationCache(),
            "litedb" => _ => new LiteDbSteampowerCalculationCache(),
            _ => throw new InvalidOperationException($"Неизвестный CalculationCache:DbProvider '{dbProvider}'. Допустимые значения: SQLite, LiteDB.")
        });

        services.TryAddSingleton<ISteampowerWorkspaceDataService, SteampowerWorkspaceDataService>();
        services.TryAddSingleton<ITreeSchemaCrudService, TreeSchemaCrudService>();
        services.TryAddSingleton<ISteampowerDailyMeasurementService, SteampowerDailyMeasurementService>();
        services.TryAddSingleton<ISteampowerInputService, SteampowerInputService>();
        services.TryAddSingleton<ISteampowerArchiveSnapshotService, SteampowerArchiveSnapshotService>();
        services.TryAddSingleton<ISteampowerArchiveComparisonService, SteampowerArchiveComparisonService>();
        services.TryAddSingleton<ISteampowerArchivedWorkspaceRecalculationService, SteampowerArchivedWorkspaceRecalculationService>();
        services.TryAddSingleton<ISteampowerWorkspaceService, SteampowerWorkspaceService>();
        services.TryAddSingleton<ISteampowerPeriodPrecheckService, SteampowerPeriodPrecheckService>();
        services.TryAddSingleton<ISteampowerCalculationAuditService, SteampowerCalculationAuditService>();
        services.TryAddSingleton<ISteampowerBusinessService, SteampowerBusinessService>();
        services.TryAddSingleton<ISteampowerCalculationWorkflowService, SteampowerCalculationWorkflowService>();

        return services;
    }

    public static IServiceCollection AddEnergyGateAutoMapper(this IServiceCollection services)
    {
        var profileMarkers = new[]
        {
            typeof(AccPointMappingsProfile),
            typeof(VirtualPortMappingsProfile),
            typeof(DevTypeMappingsProfile),
            typeof(ParamMappingsProfile),
            typeof(ArchMappingsProfile)
        };
        var assemblies = profileMarkers
            .Select(type => type.Assembly)
            .Distinct()
            .ToArray();

        services.AddAutoMapper((serviceProvider, _) =>
        {
            var logger = serviceProvider.GetService<ILoggerFactory>()?.CreateLogger("AutoMapperSetup");
            logger?.LogDebug("Registering AutoMapper profiles from assemblies: {Assemblies}", assemblies.Select(assembly => assembly.FullName));
        }, assemblies);
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, AutoMapperValidationHostedService>());
        return services;
    }

    private sealed class AutoMapperValidationHostedService(IMapper mapper, ILogger<AutoMapperValidationHostedService> logger) : IHostedService
    {
        public Task StartAsync(CancellationToken cancellationToken)
        {
            try
            {
                mapper.ConfigurationProvider.AssertConfigurationIsValid();
                logger.LogInformation("AutoMapper configuration validated successfully.");
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "AutoMapper configuration validation failed.");
                throw;
            }

            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
