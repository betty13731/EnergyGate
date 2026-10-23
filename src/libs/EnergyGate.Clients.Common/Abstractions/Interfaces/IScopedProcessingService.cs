namespace EnergyGate.Clients.Common.Abstractions.Interfaces;

public interface IScopedProcessingService
{
    Task DoWorkAsync(CancellationToken stoppingToken);
}
