using CommunityToolkit.Mvvm.Messaging;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Services;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EnergyGate.Clients.Common.HostBuilderExtensions;

/// <summary>Регистрирует клиентский фасад, расчёты и CRUD дерева Steampower.</summary>
public static class AddSteampowerServicesHostBuilderExtensions
{
    public static void ConfigureSteampowerServices(IServiceCollection services, IConfiguration? configuration = null)
    {
        if (!services.Any(descriptor => descriptor.ServiceType == typeof(IMessenger)))
            services.AddSingleton<IMessenger>(WeakReferenceMessenger.Default);

        var dbProvider = configuration?["CalculationCache:DbProvider"] ?? "SQLite";
        services.AddSingleton<ISteampowerCalculationCache>(dbProvider.Trim().ToLowerInvariant() switch
        {
            "sqlite" => _ => new SqliteSteampowerCalculationCache(),
            "litedb" => _ => new LiteDbSteampowerCalculationCache(),
            _ => throw new InvalidOperationException($"Неизвестный CalculationCache:DbProvider '{dbProvider}'. Допустимые значения: SQLite, LiteDB.")
        });
        services.AddSingleton<ISteampowerBusinessService, SteampowerBusinessService>();
        services.AddSingleton<ISteampowerCalculationWorkflowService, SteampowerCalculationWorkflowService>();
        services.AddSingleton<ITreeSchemaCrudService, TreeSchemaCrudService>();
        services.AddSingleton<ISteampowerClientService, SteampowerClientService>();
        services.AddSingleton<ICalculationWorkflowDialogService>(sp =>
            sp.GetService<ISteampowerUiServices>() ??
            sp.GetService<IDialogService>() ??
            (ICalculationWorkflowDialogService?)sp.GetService<DialogService>() ??
            throw new InvalidOperationException("Не удалось разрешить реализацию ICalculationWorkflowDialogService. Убедитесь, что зарегистрированы AddClientDialogServices() или ISteampowerUiServices."));
        services.AddSingleton<SteampowerWorkflowCoordinator>();
    }
}
