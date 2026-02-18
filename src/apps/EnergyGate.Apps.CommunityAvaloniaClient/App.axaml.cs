using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using CommunityToolkit.Mvvm.Messaging;
using EnergyGate.Apps.CommunityAvaloniaClient.Views;
using EnergyGate.Clients.Common.Abstractions;
using EnergyGate.Clients.Common.HostBuilderExtensions;
using EnergyGate.Clients.Common.Services;
using EnergyGate.Apps.CommunityAvaloniaClient.ViewModels;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Serilog;
using System.Reflection;
using Ursa.Controls;
using static CommunityToolkit.Mvvm.DependencyInjection.Ioc;
namespace EnergyGate.Apps.CommunityAvaloniaClient;

public partial class App : Application
{
    CancellationToken tokenSource = new();
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
#if DEBUG
        this.AttachDeveloperTools();
#endif
    }

    public override void OnFrameworkInitializationCompleted()
    {
        Default.ConfigureServices(ConfigureServices());
        Default.GetRequiredService<ScopedBackgroundService>().StartAsync(tokenSource);

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;

            try
            {
                ILogger<App> logger = Default.GetRequiredService<ILogger<App>>();
                EventId eventId = new EventId(id: 0, name: Assembly.GetEntryAssembly()!.GetName().Name);

                //// log that we have started...
                logger.Log(LogLevel.Information, eventId, $"Running in mode");

                // set and show
                desktop.MainWindow = Default.GetRequiredService<MainWindow>();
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
                Log.Fatal(ex, "Application terminated unexpectedly");

                ShowMessageBox("Unhandled Error", ex.Message);

                CleanUp();
                return;
            }
        }

        base.OnFrameworkInitializationCompleted();
    }
    private IServiceProvider ConfigureServices()
    {
        var serviceCollection = new ServiceCollection();
        var config = new ConfigurationBuilder();
        AddConfigurationHostBuilderExtensions.ConfigureApp(config);      

        IConfigurationRoot configurationRoot = config.Build();

        AddLoggerHostBuilderExtensions.ConfigureLogger(serviceCollection, configurationRoot);
        AddDbContextHostBuilderExtensions.ConfigureDbContext(serviceCollection, configurationRoot);
        AddAutoMapperHostBuilderExtensions.ConfigureMapper(serviceCollection);
        AddServicesHostBuilderExtensions.ConfigureServices(serviceCollection);

        // Hosted service управл€етс€ хостом; не регистрируем его как scoped IHostedService
        serviceCollection.AddScoped<ScopedBackgroundService>();
        serviceCollection.TryAddSingleton<IMessenger>(StrongReferenceMessenger.Default);
        serviceCollection.AddScoped<IScopedProcessingService, DevicesProcessingService>();
        AddFactoriesHostBuilderExtensions.ConfigureFactories(serviceCollection);
        // ¬ью модели
        serviceCollection.AddSingleton<MainViewModel>();
   //     serviceCollection.AddSingleton<DevicesPageViewModel>();
        // ¬ьюшки
        serviceCollection.AddSingleton(provider => new MainWindow { DataContext = provider.GetRequiredService<MainViewModel>() });
       serviceCollection.AddSingleton(provider => new DevicesPageView { DataContext = provider.GetRequiredService<DevicesPageViewModel>() });
        //.AddSingleton(provider => new MnemonicToolView { DataContext = provider.GetRequiredService<MnemonicViewModel>() })
        //.AddSingleton(provider => new ArchiveView { DataContext = provider.GetRequiredService<ArchiveViewModel>() })
        //.AddSingleton(provider => new ArchiveToolView { DataContext = provider.GetRequiredService<ArchiveToolViewModel>() })

     
        // ƒиалог вью модели            

        return serviceCollection.BuildServiceProvider();
    }
    private void OnShutdownRequested(object? sender, ShutdownRequestedEventArgs e)
      => CleanUp();
    private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        Exception exception = (Exception)e.ExceptionObject;

        Log.Fatal(exception, "Application terminated unexpectedly");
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
        EventId eventId = new EventId(id: 0, name: Assembly.GetEntryAssembly()!.GetName().Name);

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
        // tell the background services that we are shutting down
        //   _ = _host!.StopAsync(_cancellationTokenSource!.Token);
        Default.GetRequiredService<ScopedBackgroundService>().StopAsync(tokenSource);
        // flush logs
        Log.CloseAndFlush();
    }
}