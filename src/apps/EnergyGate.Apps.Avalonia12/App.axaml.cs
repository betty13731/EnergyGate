using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Threading;
using EnergyGate.Apps.Avalonia12.Client.Views;
using EnergyGate.Clients.Common.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EnergyGate.Apps.Avalonia12.Client;

public partial class App : Application
{
    private ServiceProvider? serviceProvider;
    private IClassicDesktopStyleApplicationLifetime? desktopLifetime;
    private readonly CancellationTokenSource startupCancellation = new();
    private Task? backgroundServiceStartTask;
    private bool shutdownInProgress;
    private bool shutdownCompleted;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
#if DEBUG
        this.AttachDeveloperTools();
#endif
        Styles.Add(new StyleInclude(new Uri("avares://EnergyGate.Apps.Avalonia12.Client"))
        {
            Source = new Uri("avares://EnergyGate.Apps.Avalonia12.Client/Themes/Styles.axaml")
        });
    }

    public override void OnFrameworkInitializationCompleted()
    {
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktopLifetime = desktop;
            desktop.ShutdownRequested += OnShutdownRequested;
            try
            {
                serviceProvider = AppServices.Configure();
                desktop.MainWindow = serviceProvider.GetRequiredService<MainWindow>();
            }
            catch (Exception exception)
            {
                serviceProvider?.GetService<ILogger<App>>()?.LogCritical(exception, "Application startup failed");
                AppErrorWindow.Show(exception.Message);
                DisposeServices();
            }
        }

        base.OnFrameworkInitializationCompleted();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime && serviceProvider is { } provider)
            backgroundServiceStartTask = StartBackgroundServiceAsync(provider);
    }

    private void OnShutdownRequested(object? sender, ShutdownRequestedEventArgs e)
    {
        if (shutdownCompleted)
            return;

        e.Cancel = true;
        if (shutdownInProgress)
            return;

        shutdownInProgress = true;
        _ = StopServicesAndShutdownAsync();
    }

    private async Task StopServicesAndShutdownAsync()
    {
        ILogger<App>? logger = serviceProvider?.GetService<ILogger<App>>();
        try
        {
            await CleanUpAsync();
        }
        catch (Exception exception)
        {
            logger?.LogCritical(exception, "Application shutdown failed");
        }
        finally
        {
            shutdownCompleted = true;
            desktopLifetime?.Shutdown();
        }
    }

    private void DisposeServices()
    {
        if (serviceProvider is not { } provider)
            return;

        serviceProvider = null;
        startupCancellation.Cancel();
        provider.Dispose();
        startupCancellation.Dispose();
    }

    private async Task StartBackgroundServiceAsync(ServiceProvider provider)
    {
        try
        {
            await Task.Run(
                () => provider.GetRequiredService<ScopedBackgroundService>().StartAsync(startupCancellation.Token),
                startupCancellation.Token);
        }
        catch (OperationCanceledException) when (startupCancellation.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            provider.GetService<ILogger<App>>()?.LogCritical(exception, "Application startup failed");
            if (!startupCancellation.IsCancellationRequested)
            {
                Dispatcher.UIThread.Post(() =>
                {
                    if (!startupCancellation.IsCancellationRequested)
                        AppErrorWindow.Show(exception.Message);
                });
            }
        }
    }

    private async Task CleanUpAsync()
    {
        if (serviceProvider is not { } provider)
            return;

        serviceProvider = null;
        startupCancellation.Cancel();
        try
        {
            if (backgroundServiceStartTask is not null)
                await backgroundServiceStartTask;

            await provider.GetRequiredService<ScopedBackgroundService>()
                .StopAsync(CancellationToken.None);
        }
        finally
        {
            provider.Dispose();
            startupCancellation.Dispose();
        }
    }

    private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is not Exception exception)
            return;

        serviceProvider?.GetService<ILogger<App>>()?.LogCritical(exception, "Application terminated unexpectedly");
        Dispatcher.UIThread.Post(() => AppErrorWindow.Show(exception.Message));
    }
}
