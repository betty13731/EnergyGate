using EnergyGate.Common.Abstractions;
using EnergyGate.Common.Contracts.DevicePolling;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Services;

namespace EnergyGate.DeviceFactory.Abstractions;

/// <summary>Предоставляет данные и операции хранения, необходимые для опроса устройств.</summary>
public interface IPollingDataGateway
{
    Task<IEnumerable<VirtualPortDto>?> GetPortsAsync(CancellationToken cancellationToken = default);
    Task<IEnumerable<(int Id, DateTime Date)>> GetLastPowerDatesAsync(CancellationToken cancellationToken = default);
    Task UpdatePointsAsync(IEnumerable<AccPointDto>? points, CancellationToken cancellationToken = default);
    Task<DevicePollingBatchAcknowledgement> SavePollingBatchAsync(DevicePollingBatch batch, CancellationToken cancellationToken = default);

    async Task SaveManualReadingAsync(int id, DateTime date, double value, DataType data, CancellationToken cancellationToken = default)
    {
        var command = PollingBatchCommands.ManualCommandType(data);
        var batch = DevicePollingBatch.Create([
            DevicePollingResult.Create(command, ("@id", id), ("@date", date), ("@data0", value))
        ]);
        var acknowledgement = await SavePollingBatchAsync(batch, cancellationToken);
        if (acknowledgement.EnsureMatches(batch) is { } error)
            throw new InvalidOperationException(error);
    }
}
