using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;
using EnergyGate.DeviceFactory.Abstractions;

namespace EnergyGate.Clients.Common.Abstractions.Interfaces;

/// <summary>Единая клиентская точка доступа к данным опроса и Steampower.</summary>
public interface IDataGateway
{
    IPollingDataGateway Data { get; }
    ISteampowerBusinessService Steampower { get; }
    IVirtualPortService VirtualPorts { get; }
    ITreeSchemaCrudService TreeSchema { get; }

    Task<InputWorkspace> LoadInputWorkspaceAsync(ReportPeriod period, CancellationToken cancellationToken = default) =>
        Steampower.LoadInputWorkspaceAsync(period, cancellationToken);

    Task SaveInputAsync(int id, DateTime date, double value, DataType data, CancellationToken cancellationToken = default) =>
        Data.SaveManualReadingAsync(id, date, value, data, cancellationToken);

    Task<IReadOnlyList<DatabaseAvailabilityDto>> CheckDatabaseAvailabilityAsync(
        DatabaseAvailabilityScope scope,
        CancellationToken cancellationToken = default);
}
