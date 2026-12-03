using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Common.Abstractions;
using EnergyGate.Common.Contracts.DevicePolling;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.DeviceFactory.Abstractions;

namespace EnergyGate.Clients.Common.Services;

/// <summary>Явно отклоняет операции до реализации единого WebAPI gateway.</summary>
public class WebApiDataGatewayStub : IDataGateway, IDeviceDataGateway
{
    private static NotSupportedException CreateNotImplementedException() =>
        new("DeviceData:Mode is WebApi, but the unified WebAPI client gateway has not been implemented.");

    public IDeviceDataGateway DeviceData => this;
    public ISteampowerBusinessService Steampower => throw CreateNotImplementedException();
    public IVirtualPortService VirtualPorts => throw CreateNotImplementedException();
    public ITreeSchemaCrudService TreeSchema => throw CreateNotImplementedException();

    public Task<IReadOnlyList<DatabaseAvailabilityDto>> CheckDatabaseAvailabilityAsync(
        DatabaseAvailabilityScope scope,
        CancellationToken cancellationToken = default) =>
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
