using CommunityToolkit.Mvvm.Messaging;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Services;
using Microsoft.Extensions.DependencyInjection;

namespace EnergyGate.Clients.Common.HostBuilderExtensions;

public static class DialogServiceRegistrationExtensions
{
    public static IServiceCollection AddClientDialogServices(this IServiceCollection services)
    {
        if (!services.Any(descriptor => descriptor.ServiceType == typeof(IMessenger)))
            services.AddSingleton<IMessenger>(WeakReferenceMessenger.Default);
        services.AddSingleton<DialogService>();
        services.AddSingleton<IDialogService>(provider => provider.GetRequiredService<DialogService>());
        services.AddSingleton<ICalculationWorkflowDialogService>(provider => provider.GetRequiredService<DialogService>());
        return services;
    }
}
