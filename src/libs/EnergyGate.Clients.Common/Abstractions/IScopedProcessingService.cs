namespace EnergyGate.Clients.Common.Abstractions;

public interface IScopedProcessingService
{
    Task DoWorkAsync(CancellationToken stoppingToken);
}
