using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;
using EnergyGate.DeviceFactory.Abstractions;

namespace EnergyGate.Clients.Common.Abstractions.Interfaces;

/// <summary>Единая клиентская точка доступа к данным опроса и Steampower.</summary>
public interface IDataGateway
{
    IDeviceDataGateway DeviceData { get; }
    ISteampowerBusinessService Steampower { get; }
    IVirtualPortService VirtualPorts { get; }
    ITreeSchemaCrudService TreeSchema { get; }

    Task<bool> ArchiveExistsAsync(ReportPeriod period, CancellationToken cancellationToken = default) =>
        Steampower.ArchiveExistsAsync(period, cancellationToken);

    Task<IReadOnlyList<DailyMeasurementDto>> LoadDailyMeasurementsAsync(ReportPeriod period, CancellationToken cancellationToken = default, bool forceReload = false) =>
        Steampower.LoadDailyMeasurementsAsync(period, cancellationToken, forceReload);

    Task<CalculationAuditReport> AuditArchiveCalculationAsync(ReportPeriod period, CancellationToken cancellationToken = default, bool forceReload = false) =>
        Steampower.AuditArchiveCalculationAsync(period, cancellationToken, forceReload);

    Task<PointStateAuditReport> AuditArchivePointStateAsync(ReportPeriod period, CancellationToken cancellationToken = default) =>
        Steampower.AuditArchivePointStateAsync(period, cancellationToken);

    Task<(IReadOnlyList<MeasurementNodeDto> Workspace, IReadOnlyList<MeasurementNodeDto> Templates)> LoadWorkspaceDataAsync(
        ReportPeriod period, CancellationToken cancellationToken = default, bool forceReload = false,
        bool saveNewArchive = false, CalculationStructureChoice structureChoice = CalculationStructureChoice.ArchivedTree) =>
        Steampower.LoadWorkspaceDataAsync(period, cancellationToken, forceReload, saveNewArchive, structureChoice);

    Task SaveArchiveTreeAsync(IReadOnlyList<MeasurementNodeDto> nodes, ReportPeriod period, CancellationToken cancellationToken = default) =>
        Steampower.SaveArchiveTreeAsync(nodes, period, cancellationToken);

    Task<int> DeleteArchiveTreeAsync(ReportPeriod period, CancellationToken cancellationToken = default) =>
        Steampower.DeleteArchiveTreeAsync(period, cancellationToken);

    Task SaveInputAsync(int id, DateTime date, double value, DataType data, CancellationToken cancellationToken = default) =>
        Steampower.SaveInputAsync(id, date, value, data, cancellationToken);

    Task<IReadOnlyList<DatabaseAvailabilityDto>> CheckDatabaseAvailabilityAsync(
        DatabaseAvailabilityScope scope,
        CancellationToken cancellationToken = default);
}
