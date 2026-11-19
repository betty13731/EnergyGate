using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;
using EnergyGate.Common.Enums;

namespace EnergyGate.Core.BusinessLogic.Abstractions;

/// <summary>Операции Steampower, включая доступ к портам и расчётным данным.</summary>
public interface ISteampowerBusinessService
{
    Task<IReadOnlyList<DatabaseAvailabilityDto>> CheckDatabaseAvailabilityAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<VirtualPortSummaryDto>> GetVirtualPortsAsync(CancellationToken cancellationToken = default);
    IAsyncEnumerable<VirtualPortAvailabilityDto> CheckVirtualPortAvailabilityAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PortCounterDto>> GetPortCountersAsync(int portId, CancellationToken cancellationToken = default);
    Task UpdatePortSchematicCoordinatesAsync(int portId, SchematicPortCoordinatesDto coordinates, CancellationToken cancellationToken = default);
    Task ClearPortSchematicCoordinatesAsync(int portId, CancellationToken cancellationToken = default);
    Task<bool> ArchiveExistsAsync(ReportPeriod period, CancellationToken cancellationToken = default);
    Task<SteampowerPeriodPrecheckResult> PrecheckPeriodAsync(ReportPeriod period, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<MeasurementNodeDto> Workspace, IReadOnlyList<MeasurementNodeDto> Templates)> LoadWorkspaceDataAsync(ReportPeriod period, CancellationToken cancellationToken = default, bool forceReload = false, bool recalculateArchived = true, bool saveNewArchive = true, CalculationStructureChoice structureChoice = CalculationStructureChoice.ArchivedTree);
    Task<CalculationAuditReport> AuditArchiveCalculationAsync(ReportPeriod period, CancellationToken cancellationToken = default, bool forceReload = false);
    Task<PointStateAuditReport> AuditArchivePointStateAsync(ReportPeriod period, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DailyMeasurementDto>> LoadDailyMeasurementsAsync(ReportPeriod period, CancellationToken cancellationToken = default, bool forceReload = false);
    Task SaveArchiveTreeAsync(IReadOnlyList<MeasurementNodeDto> nodes, ReportPeriod period, CancellationToken cancellationToken = default);
    Task<int> DeleteArchiveTreeAsync(ReportPeriod period, CancellationToken cancellationToken = default);
    Task<int> DeleteArchiveTreeDataAsync(ReportPeriod period, CancellationToken cancellationToken = default);
    Task ClearPeriodCalculationCacheAsync(ReportPeriod period, CancellationToken cancellationToken = default);
    Task SaveInputAsync(int id, DateTime date, double value, DataType data, CancellationToken cancellationToken = default);
}
