using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.HostBuilderExtensions;
using EnergyGate.Clients.Common.Services;
using EnergyGate.Clients.Common.Services.Steampower;
using EnergyGate.Clients.Common.ViewModels.Steampower;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EnergyGate.Clients.Common.HostBuilderExtensions.Steampower;

public static class ClientHostBuilderExtensions
{
    public static IServiceCollection AddSteampowerClientServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSingleton<IConfiguration>(configuration);

        AddLoggerHostBuilderExtensions.ConfigureLogger(services, configuration);
        AddServicesHostBuilderExtensions.ConfigureClientDataGateway(services, configuration);
        AddDbContextHostBuilderExtensions.ConfigureDbContext(services, configuration);
        AddAutoMapperHostBuilderExtensions.ConfigureMapper(services);
        ServicesRegistrationExtensions.ConfigureSteampowerServices(services, configuration);

        services.AddClientDialogServices();
        services.AddSteampowerReportServices();
        services.AddSingleton<IReportExportWorkflow, ReportExportWorkflow>();
        services.AddSingleton<PortSchemeViewModel>();
        services.AddSingleton<MainViewModel>();

        return services;
    }
}
