using CommunityToolkit.Mvvm.Messaging;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Abstractions.Interfaces.Steampower;
using EnergyGate.Clients.Common.HostBuilderExtensions;
using EnergyGate.Clients.Common.Services.Steampower;
using EnergyGate.Common.Enums;
using EnergyGate.Common.Options;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Extensions;
using EnergyGate.Core.BusinessLogic.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EnergyGate.Clients.Common.HostBuilderExtensions.Steampower;

/// <summary>Регистрирует клиентский фасад, расчёты и CRUD дерева Steampower.</summary>
public static class ServicesRegistrationExtensions
{
    public static void ConfigureSteampowerServices(IServiceCollection services, IConfiguration? configuration = null)
    {
        if (!services.Any(descriptor => descriptor.ServiceType == typeof(IMessenger)))
            services.AddSingleton<IMessenger>(WeakReferenceMessenger.Default);

        var dataMode = configuration?.GetSection("DeviceData").Get<DeviceDataOptions>()?.Mode ?? DeviceDataMode.Direct;
        if (dataMode == DeviceDataMode.Direct)
        {
            services.AddEnergyGateSteampowerServices(configuration);
        }
        services.TryAddSingleton<ISteampowerCalculationWorkflowService, SteampowerCalculationWorkflowService>();
        services.TryAddSingleton<IClientService, ClientService>();
        services.TryAddSingleton<ICalculationWorkflowDialogService>(sp =>
            sp.GetService<IUiServices>() ??
            sp.GetService<IDialogService>() ??
            (ICalculationWorkflowDialogService?)sp.GetService<DialogService>() ??
            throw new InvalidOperationException("Не удалось разрешить реализацию ICalculationWorkflowDialogService. Убедитесь, что зарегистрированы AddClientDialogServices() или IUiServices."));
        services.TryAddSingleton<WorkflowCoordinator>();
    }
}
