using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
namespace EnergyGate.Clients.Common.Services;

public class ScopedBackgroundService : BackgroundService
{
    private readonly ILogger<ScopedBackgroundService> _logger;
    private readonly IServiceProvider _serviceProvider;
    public ScopedBackgroundService(
        IServiceProvider serviceProvider,
        ILogger<ScopedBackgroundService> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }    

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            $"{nameof(ScopedBackgroundService)} is running.");

        await DoWorkAsync(stoppingToken);
    }

    private async Task DoWorkAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            $"{nameof(ScopedBackgroundService)} is working.");

        await using var scope = _serviceProvider.CreateAsyncScope();
        var scopedProcessingService =
            scope.ServiceProvider.GetRequiredService<IScopedProcessingService>();

        await scopedProcessingService.DoWorkAsync(stoppingToken);
    }

    public override async Task StopAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            $"{nameof(ScopedBackgroundService)} is stopping.");

        try
        {
            await base.StopAsync(stoppingToken);
        }
        finally
        {
            if (ExecuteTask is { IsCompleted: false })
                _logger.LogWarning("Время ожидания остановки истекло: обработка опроса ещё выполняется.");
        }
    }
}

