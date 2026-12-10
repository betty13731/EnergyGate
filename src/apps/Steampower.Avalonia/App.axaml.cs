using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using CommunityToolkit.Mvvm.DependencyInjection;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Abstractions.Interfaces.Steampower;
using EnergyGate.Clients.Common.HostBuilderExtensions;
using EnergyGate.Clients.Common.HostBuilderExtensions.Steampower;
using EnergyGate.Clients.Common.Messages.Steampower;
using EnergyGate.Clients.Common.Services.Steampower;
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

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
#if DEBUG
        this.AttachDeveloperTools();
#endif
        Styles.Add(new StyleInclude(new Uri("avares://Steampower.Avalonia"))
        {
            Source = new Uri("avares://Steampower.Avalonia/Themes/Styles.axaml")
        });
    }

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
                serviceCollection.AddSteampowerClientServices(configuration);

                serviceCollection.AddSingleton<IClipboardService, AvaloniaClipboardService>();
                serviceCollection.AddSingleton<AvaloniaDialogService>();
                serviceCollection.AddSingleton<IReportExportDialogService>(provider => provider.GetRequiredService<AvaloniaDialogService>());
                serviceCollection.AddSingleton<AvaloniaDialogMessageHandler>();
                serviceCollection.AddSingleton<IUiServices, SteampowerUiServices>();
                serviceCollection.AddSingleton(provider => new MainWindow(provider.GetRequiredService<MainViewModel>()));

                services = serviceCollection.BuildServiceProvider();
                Ioc.Default.ConfigureServices(services);
                services.GetRequiredService<AvaloniaDialogMessageHandler>();
                services.GetRequiredService<WorkflowCoordinator>();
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
