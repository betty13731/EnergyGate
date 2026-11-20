using EnergyGate.Common.Abstractions;
using EnergyGate.Common.Contracts.DevicePolling;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.DeviceFactory.Abstractions;

namespace EnergyGate.Clients.Common.Services;

/// <summary>Заглушка будущего WebAPI доступа к данным опроса.</summary>
public sealed class WebApiDeviceDataGatewayStub : IDeviceDataGateway
{
    private static NotSupportedException CreateNotImplementedException() =>
        new("DeviceData:Mode is WebApi, but the WebAPI device-data gateway has not been implemented.");

    public Task<DatabaseAvailabilityDto> CheckDatabaseAvailabilityAsync(CancellationToken cancellationToken = default) =>
        throw CreateNotImplementedException();

    public Task<IEnumerable<VirtualPortDto>?> GetPortsAsync(CancellationToken cancellationToken = default) =>
        throw CreateNotImplementedException();

    public Task<IEnumerable<(int Id, DateTime Date)>> GetLastPowerDatesAsync(CancellationToken cancellationToken = default) =>
        throw CreateNotImplementedException();

    public Task UpdatePointsAsync(IEnumerable<AccPointDto>? points, CancellationToken cancellationToken = default) =>
        throw CreateNotImplementedException();

    public Task<DevicePollingBatchAcknowledgement> SavePollingBatchAsync(DevicePollingBatch batch, CancellationToken cancellationToken = default) =>
        throw CreateNotImplementedException();

}
