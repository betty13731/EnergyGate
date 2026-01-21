using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Data.Core;
using Avalonia.Data.Core.Plugins;
using Avalonia.Markup.Xaml;
using CommunityToolkit.Mvvm.Messaging;
using EnergyGate.Apps.CommunityAvaloniaClient.Views;
using EnergyGate.Apps.HostBuilderExtensions;
using EnergyGate.Common.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MsBox.Avalonia;
using MsBox.Avalonia.Enums;
using Serilog;
using System;
using System.Reflection;
using static CommunityToolkit.Mvvm.DependencyInjection.Ioc;
namespace EnergyGate.Apps.CommunityAvaloniaClient;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        Default.ConfigureServices(ConfigureServices());
        Default.GetRequiredService<IService>().Start();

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
        var stream = Assembly.GetAssembly(typeof(App))?.GetManifestResourceStream($"{typeof(App).Namespace}.appsettings.json");
        if (stream != null)
        {
            var config = new ConfigurationBuilder()
                     .AddJsonStream(stream)
                     .Build();
            AddLoggerHostBuilderExtensions.ConfigureLogger(serviceCollection, config);

            serviceCollection.AddOptions<AppOptions>()
            .Bind(config.GetSection(nameof(AppOptions)), options => options.BindNonPublicProperties = true);

            var _appOptions = config.GetSection($"{nameof(AppOptions)}").Get<AppOptions>();
            _isDevelopment = _appOptions?.Development ?? true;
            _communicationProtocol = _appOptions?.CommunicationProtocol ?? "Modbus";

            serviceCollection.AddOptions<ModbusClientOptions>()
                         .Bind(config.GetSection($"{nameof(ModbusClientOptions)}:" +
                         $"{(_isDevelopment ? "Development" : "Production")}"),
               options => options.BindNonPublicProperties = true);

            serviceCollection.AddOptions<UdpOptions>()
               .Bind(config.GetSection(nameof(UdpOptions)), options => options.BindNonPublicProperties = true);

            serviceCollection.AddOptions<MqttOptions>()
              .Bind(config.GetSection(nameof(MqttOptions)), options => options.BindNonPublicProperties = true);

            DbConfiguration.ConfigureDbContext(serviceCollection, config);

            serviceCollection.AddHostedService<ScopedBackgroundService>()
                             .AddSingleton<IMessenger>(StrongReferenceMessenger.Default)
                             .AddScoped<IScopedProcessingService, DevicesProcessingService>();
            // Вьюшки
            serviceCollection.AddSingleton(provider => new MainWindow { DataContext = provider.GetRequiredService<MainViewModel>() });
            //.AddSingleton(provider => new MnemonicView { DataContext = provider.GetRequiredService<MnemonicViewModel>() })
            //.AddSingleton(provider => new MnemonicToolView { DataContext = provider.GetRequiredService<MnemonicViewModel>() })
            //.AddSingleton(provider => new ArchiveView { DataContext = provider.GetRequiredService<ArchiveViewModel>() })
            //.AddSingleton(provider => new ArchiveToolView { DataContext = provider.GetRequiredService<ArchiveToolViewModel>() })

            // Вью модели
            serviceCollection.AddTransient<MainViewModel>();

            // Диалог вью модели            

            // Сервисы
        }
        return serviceCollection
            .BuildServiceProvider();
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

    private void ShowMessageBox(string title, string message)
    {
        MsBox.Avalonia.Base.IMsBox<MsBox.Avalonia.Enums.ButtonResult> messageBoxStandardWindow = MessageBoxManager
            .GetMessageBoxStandard(title, message, ButtonEnum.Ok, Icon.Stop);

        messageBoxStandardWindow.ShowAsync();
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
    protected virtual void OnShutdownRequested(ShutdownRequestedEventArgs e)
    {
        Default.GetRequiredService<IService>().Stop();
        ShutdownRequested?.Invoke(this, e);
    }
    public event EventHandler<ShutdownRequestedEventArgs>? ShutdownRequested;
    private void CleanUp()
    {
        // tell the background services that we are shutting down
        //   _ = _host!.StopAsync(_cancellationTokenSource!.Token);
        Default.GetRequiredService<IService>().Stop();
        // flush logs
        Log.CloseAndFlush();
    }
}