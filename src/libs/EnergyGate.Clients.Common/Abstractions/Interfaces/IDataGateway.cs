using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.DeviceFactory.Abstractions;

namespace EnergyGate.Clients.Common.Abstractions.Interfaces;

/// <summary>Единая клиентская точка доступа к данным опроса и Steampower.</summary>
public interface IDataGateway
{
    IDeviceDataGateway DeviceData { get; }
    ISteampowerBusinessService Steampower { get; }
    IVirtualPortService VirtualPorts { get; }
    ITreeSchemaCrudService TreeSchema { get; }

    Task<IReadOnlyList<DatabaseAvailabilityDto>> CheckDatabaseAvailabilityAsync(
        DatabaseAvailabilityScope scope,
        CancellationToken cancellationToken = default);
}
