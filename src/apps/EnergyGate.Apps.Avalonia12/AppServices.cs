using EnergyGate.Apps.Avalonia12.Client.ViewModels;
using EnergyGate.Apps.Avalonia12.Client.Views;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.HostBuilderExtensions;
using EnergyGate.Clients.Common.Services;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EnergyGate.Apps.Avalonia12.Client;

internal static class AppServices
{
    public static ServiceProvider Configure()
    {
        var configurationBuilder = new ConfigurationBuilder();
        AddConfigurationHostBuilderExtensions.ConfigureApp(configurationBuilder);
        IConfiguration configuration = configurationBuilder.Build();

        var services = new ServiceCollection();
        AddLoggerHostBuilderExtensions.ConfigureLogger(services, configuration);
        AddDbContextHostBuilderExtensions.ConfigureDbContext(services, configuration);
        AddAutoMapperHostBuilderExtensions.ConfigureMapper(services);
        AddServicesHostBuilderExtensions.ConfigureServices(services, configuration);
        AddFactoriesHostBuilderExtensions.ConfigureFactories(services);

        services.TryAddSingleton<IMessenger>(WeakReferenceMessenger.Default);
        services.AddScoped<ScopedBackgroundService>();
        services.AddScoped<IScopedProcessingService, DevicesProcessingService>();
        services.AddTransient<DevicesPageViewModel>();
        services.AddTransient<HomePageViewModel>();
        services.AddTransient<MainViewModel>(provider => new MainViewModel(
            provider.GetRequiredService<IMessenger>(),
            () => provider.GetRequiredService<DevicesPageViewModel>(),
            () => provider.GetRequiredService<HomePageViewModel>()));
        services.AddSingleton(provider => new MainWindow
        {
            DataContext = provider.GetRequiredService<MainViewModel>()
        });

        return services.BuildServiceProvider();
    }
}
