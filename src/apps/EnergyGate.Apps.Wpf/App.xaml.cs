using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

using CommunityToolkit.Mvvm.Messaging;

using EnergyGate.Apps.Wpf.HostBuilderExtensions;
using EnergyGate.Clients.Common.Services;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using H.NotifyIcon;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using EnergyGate.Clients.Common.HostBuilderExtensions;
namespace EnergyGate.Apps.Wpf.Client;

/// <summary>Настраивает сервисы, главное окно и жизненный цикл WPF-клиента опроса.</summary>
public partial class App : Application
{
    private TaskbarIcon? notifyIcon;
    private readonly IHost _host;
    private readonly CancellationTokenSource _cts = new();

    public App()
    {
        _host = CreateHostBuilder().Build();
    }

    public static IHostBuilder CreateHostBuilder(string[] args = null)
    {
        return Host.CreateDefaultBuilder(args)
             .AddConfiguration()
             .AddLogger()
             .AddDbContext()
             .AddAutoMapper()
             .AddServices()
             .ConfigureServices((context, services) =>
             {
                 // Hosted service управляется хостом; не регистрируем его как scoped IHostedService
                 services.AddHostedService<ScopedBackgroundService>();
                 services.TryAddSingleton<IMessenger>(StrongReferenceMessenger.Default);
                 services.AddScoped<IScopedProcessingService, DevicesProcessingService>();
             })
             .AddFactories()
             .AddViewModels()
             .AddViews();
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var logger = _host.Services.GetService<ILogger<App>>();

        try
        {
            // Запускаем хост (зарегистрированные IHostedService будут запущены автоматически)
            await _host.StartAsync(_cts.Token).ConfigureAwait(false);

            // Создаём главное окно через DI
            MainWindow = _host.Services.GetRequiredService<MainWindow>();
            MainWindow.Show();

            // Создаём и инициализируем иконку в трее
            notifyIcon = (TaskbarIcon)FindResource("NotifyIcon");
            notifyIcon.ForceCreate(true);
        }
        catch (Exception ex)
        {
            logger?.LogCritical(ex, "Не удалось запустить приложение.");
            MessageBox.Show("Ошибка при запуске приложения. Проверьте журналы.", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            // Гарантированно завершить процесс с ошибкой
            Shutdown(-1);
        }
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        var logger = _host.Services.GetService<ILogger<App>>();

        try
        {
            // Сначала освобождаем ресурсы UI (иконка в трее)
            notifyIcon?.Dispose();
            notifyIcon = null;

            // Запрашиваем остановку хоста с таймаутом
            using var stopCts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            // Отменяем локальный CTS чтобы уведомить фоновые задачи при необходимости
            _cts.Cancel();

            await _host.StopAsync(stopCts.Token).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "Ошибка при остановке приложения.");
        }
        finally
        {
            _host.Dispose();
            _cts.Dispose();
            base.OnExit(e);
        }
    }
}

