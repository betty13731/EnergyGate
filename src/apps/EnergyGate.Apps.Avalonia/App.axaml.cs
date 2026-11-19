using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using CommunityToolkit.Mvvm.Messaging;
using EnergyGate.Apps.Avalonia.Client.ViewModels;
using EnergyGate.Apps.Avalonia.Client.Views;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.HostBuilderExtensions;
using EnergyGate.Clients.Common.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using StatusBar.Avalonia.Themes;
using System.Reflection;
using Ursa.Controls;
using static CommunityToolkit.Mvvm.DependencyInjection.Ioc;
namespace EnergyGate.Apps.Avalonia.Client;

/// <summary>Настраивает сервисы и жизненный цикл Avalonia-клиента опроса устройств.</summary>
public partial class App : Application
{
    private readonly CancellationToken tokenSource = new();
    private ServiceProvider? serviceProvider;
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
#if DEBUG
        this.AttachDeveloperTools();
#endif
    }
    public StatusBarTheme StatusBarTheme => Styles.OfType<StatusBarTheme>().First();
    public override void OnFrameworkInitializationCompleted()
    {
        var services = ConfigureServices();
        serviceProvider = services;
        Default.ConfigureServices(services);
        Default.GetRequiredService<ScopedBackgroundService>().StartAsync(tokenSource);

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;

            try
            {
                ILogger<App> logger = Default.GetRequiredService<ILogger<App>>();
                EventId eventId = new (id: 0, name: Assembly.GetEntryAssembly()!.GetName().Name);

                //// log that we have started...
                logger.Log(LogLevel.Information, eventId, $"Running in mode");

                // set and show
                desktop.MainWindow = Default.GetRequiredService<MainWindow>();
                desktop.MainWindow.Closed += (s,f) => { CleanUp(); Environment.Exit(0); };
                desktop.ShutdownRequested += OnShutdownRequested;

                // startup background services
                //   _ = _host.StartAsync(_cancellationTokenSource.Token);
            }
            catch (OperationCanceledException)
            {
                // skip
            }
            catch (Exception ex)
            {
                Default.GetRequiredService<ILogger<App>>().LogCritical(ex, "Application terminated unexpectedly");

                ShowMessageBox("Unhandled Error", ex.Message);

                CleanUp();
                return;
            }
        }

        base.OnFrameworkInitializationCompleted();
    }
    private Microsoft.Extensions.DependencyInjection.ServiceProvider ConfigureServices()
    {
        var serviceCollection = new ServiceCollection();
        var config = new ConfigurationBuilder();
        AddConfigurationHostBuilderExtensions.ConfigureApp(config);      

        IConfigurationRoot configurationRoot = config.Build();

        AddLoggerHostBuilderExtensions.ConfigureLogger(serviceCollection, configurationRoot);
        AddDbContextHostBuilderExtensions.ConfigureDbContext(serviceCollection, configurationRoot);
        AddAutoMapperHostBuilderExtensions.ConfigureMapper(serviceCollection);
        AddServicesHostBuilderExtensions.ConfigureServices(serviceCollection, configurationRoot);

        // Hosted service ����������� ������; �� ������������ ��� ��� scoped IHostedService
        serviceCollection.AddScoped<ScopedBackgroundService>();
        serviceCollection.TryAddSingleton<IMessenger>(WeakReferenceMessenger.Default);
        serviceCollection.AddScoped<IScopedProcessingService, DevicesProcessingService>();
        AddFactoriesHostBuilderExtensions.ConfigureFactories(serviceCollection);
        // ��� ������
        serviceCollection.AddTransient<MainViewModel>();
        serviceCollection.AddTransient<DevicesPageViewModel>();
        // ������
        serviceCollection.AddSingleton(provider => new MainWindow { DataContext = provider.GetRequiredService<MainViewModel>() });
       serviceCollection.AddSingleton(provider => new DevicesPageView { DataContext = provider.GetRequiredService<DevicesPageViewModel>() });
        //.AddSingleton(provider => new MnemonicToolView { DataContext = provider.GetRequiredService<MnemonicViewModel>() })
        //.AddSingleton(provider => new ArchiveView { DataContext = provider.GetRequiredService<ArchiveViewModel>() })
        //.AddSingleton(provider => new ArchiveToolView { DataContext = provider.GetRequiredService<ArchiveToolViewModel>() })

     
        // ������ ��� ������            

        return serviceCollection.BuildServiceProvider();
    }
    private void OnShutdownRequested(object? sender, ShutdownRequestedEventArgs e)
      => CleanUp();
    private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        Exception exception = (Exception)e.ExceptionObject;

        Default.GetRequiredService<ILogger<App>>().LogCritical(exception, "Application terminated unexpectedly");
        ShowMessageBox("Unhandled Error", exception.Message);

        CleanUp();
    }

    private async void ShowMessageBox(string title, string message)
    {
        await MessageBox.ShowAsync(message, title, icon: MessageBoxIcon.Stop, button: MessageBoxButton.OK);
    }
    //protected virtual void This_ShutdownRequested(object? sender, ShutdownRequestedEventArgs e)
    //{
    //    Debug.WriteLine($"App.{nameof(This_ShutdownRequested)}");
    //    OnShutdownRequested(e);
    //}
    private void LogStartingMode()
    {
        // Get the Launch mode
        bool isDevelopment = string.Equals(Environment.GetEnvironmentVariable("DOTNET_MODIFIABLE_ASSEMBLIES"), "debug",
            StringComparison.InvariantCultureIgnoreCase);

        // initialize a logger & EventId
        ILogger<App>? logger = Default.GetRequiredService<ILogger<App>>();
        EventId eventId = new (id: 0, name: Assembly.GetEntryAssembly()!.GetName().Name);

        // log a test pattern for each log level
        //logger.TestPattern(eventId: eventId);

        //// log that we have started...
        logger.Log(LogLevel.Information, eventId, $"Running in {(isDevelopment ? "Debug" : "Release")} mode");
    }
    protected virtual async Task OnShutdownRequested(ShutdownRequestedEventArgs e)
    {
       await Default.GetRequiredService<ScopedBackgroundService>().StopAsync(tokenSource);
      //  Default.GetRequiredService<IService>().Stop();
        ShutdownRequested?.Invoke(this, e);
    }
    public event EventHandler<ShutdownRequestedEventArgs>? ShutdownRequested;
    private void CleanUp()
    {
        if (serviceProvider is null)
            return;

        // tell the background services that we are shutting down
        //   _ = _host!.StopAsync(_cancellationTokenSource!.Token);
        Default.GetRequiredService<ScopedBackgroundService>().StopAsync(tokenSource);
        // flush logs
        serviceProvider?.Dispose();
        serviceProvider = null;
    }
}