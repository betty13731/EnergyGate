using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using CommunityToolkit.Mvvm.DependencyInjection;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.HostBuilderExtensions;
using EnergyGate.Clients.Common.Messages.Steampower;
using EnergyGate.Clients.Common.Services;
using EnergyGate.Clients.Common.ViewModels.Steampower;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Steampower.Avalonia.Services;

namespace Steampower.Avalonia;

/// <summary>Создает контейнер сервисов Avalonia-клиента и запускает главное окно.</summary>
public partial class App : Application
{
    private ServiceProvider? services;
    public static MainWindow? MainWindow { get; private set; }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    /// <summary>Настраивает DI, очищает кэш и завершает запуск desktop UI.</summary>
    public override async void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            try
            {
                var configurationBuilder = new ConfigurationBuilder();
                AddConfigurationHostBuilderExtensions.ConfigureApp(configurationBuilder);
                var configuration = configurationBuilder.Build();
                var serviceCollection = new ServiceCollection();
                serviceCollection.AddSingleton<IConfiguration>(configuration);

                AddLoggerHostBuilderExtensions.ConfigureLogger(serviceCollection, configuration);
                AddDbContextHostBuilderExtensions.ConfigureDbContext(serviceCollection, configuration);
                AddAutoMapperHostBuilderExtensions.ConfigureMapper(serviceCollection);
                AddSteampowerServicesHostBuilderExtensions.ConfigureSteampowerServices(serviceCollection, configuration);

                serviceCollection.AddSingleton<IMessenger>(WeakReferenceMessenger.Default);
                serviceCollection.AddSteampowerReportServices();
                serviceCollection.AddSingleton<PortWorkspaceViewModel>();
                serviceCollection.AddSingleton<IClipboardService, AvaloniaClipboardService>();
                serviceCollection.AddClientDialogServices();
                serviceCollection.AddSingleton<AvaloniaDialogService>();
                serviceCollection.AddSingleton<IReportExportDialogService>(provider => provider.GetRequiredService<AvaloniaDialogService>());
                serviceCollection.AddSingleton<IReportExportWorkflow, ReportExportWorkflow>();
                serviceCollection.AddSingleton<AvaloniaDialogMessageHandler>();
                serviceCollection.AddSingleton<ISteampowerUiServices, SteampowerUiServices>();
                serviceCollection.AddSingleton<SteampowerViewModel>();
                serviceCollection.AddSingleton(provider => new MainWindow(provider.GetRequiredService<SteampowerViewModel>()));

                services = serviceCollection.BuildServiceProvider();
                Ioc.Default.ConfigureServices(services);
                services.GetRequiredService<AvaloniaDialogMessageHandler>();
                services.GetRequiredService<SteampowerWorkflowCoordinator>();
                var clearCache = new ClearCalculationCacheRequest();
                _ = services.GetRequiredService<IMessenger>().Send(clearCache);
                if (!clearCache.HasReceivedResponse)
                    throw new InvalidOperationException("Обработчик ClearCalculationCacheRequest не зарегистрирован.");
                await clearCache.Response;

                MainWindow = services.GetRequiredService<MainWindow>();
                desktop.MainWindow = MainWindow;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine($"Не удалось запустить Steampower: {exception}");
                services?.Dispose();
                services = null;
                desktop.MainWindow = new Window
                {
                    Title = "Ошибка запуска Steampower",
                    Width = 560,
                    Height = 220,
                    Content = new StackPanel
                    {
                        Margin = new Thickness(20),
                        Spacing = 12,
                        Children =
                        {
                            new TextBlock
                            {
                                Text = $"Не удалось запустить клиент.\n\n{exception.Message}",
                                TextWrapping = TextWrapping.Wrap
                            },
                            new Button
                            {
                                Content = "Закрыть",
                                HorizontalAlignment = HorizontalAlignment.Right,
                                Command = new RelayCommand(() => desktop.Shutdown(-1))
                            }
                        }
                    }
                };
            }
        }

        base.OnFrameworkInitializationCompleted();
    }
}
