using EnergyGate.Common.Abstractions;
using EnergyGate.Common.Contracts.DevicePolling;
using EnergyGate.Core.BusinessLogic.Contracts;

namespace EnergyGate.DeviceFactory.Abstractions;

/// <summary>Предоставляет данные и операции хранения, необходимые для опроса устройств.</summary>
public interface IDeviceDataGateway
{
    Task<DatabaseAvailabilityDto> CheckDatabaseAvailabilityAsync(CancellationToken cancellationToken = default);
    Task<IEnumerable<VirtualPortDto>?> GetPortsAsync(CancellationToken cancellationToken = default);
    Task<IEnumerable<(int Id, DateTime Date)>> GetLastPowerDatesAsync(CancellationToken cancellationToken = default);
    Task UpdatePointsAsync(IEnumerable<AccPointDto>? points, CancellationToken cancellationToken = default);
    Task<DevicePollingBatchAcknowledgement> SavePollingBatchAsync(DevicePollingBatch batch, CancellationToken cancellationToken = default);
}
