namespace EnergyGate.Clients.Abstractions;

public interface IScopedProcessingService
{
    Task DoWorkAsync(CancellationToken stoppingToken);
}
