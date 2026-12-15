using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;
using EnergyGate.Common.Enums;

namespace EnergyGate.Core.BusinessLogic.Abstractions;

/// <summary>Операции расчётов, архивов и измерений Steampower.</summary>
public interface ISteampowerBusinessService
{
    Task<bool> ArchiveExistsAsync(ReportPeriod period, CancellationToken cancellationToken = default);
    Task<SteampowerPeriodPrecheckResult> PrecheckPeriodAsync(ReportPeriod period, CancellationToken cancellationToken = default);
    Task<SteampowerCalculationRunSnapshot> CreateCalculationRunSnapshotAsync(
        ReportPeriod period,
        CalculationStructureChoice structureChoice,
        CancellationToken cancellationToken = default);
    Task LoadCurrentCalculationRunDataAsync(
        SteampowerCalculationRunSnapshot snapshot,
        CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<MeasurementNodeDto> Workspace, IReadOnlyList<MeasurementNodeDto> Templates)> LoadWorkspaceDataAsync(ReportPeriod period, CancellationToken cancellationToken = default, bool forceReload = false, bool saveNewArchive = true, CalculationStructureChoice structureChoice = CalculationStructureChoice.ArchivedTree);
    Task<(IReadOnlyList<MeasurementNodeDto> Workspace, IReadOnlyList<MeasurementNodeDto> Templates)> LoadWorkspaceDataFromSnapshotAsync(SteampowerCalculationRunSnapshot snapshot, bool saveNewArchive = true, CancellationToken cancellationToken = default);
    Task<CalculationAuditReport> AuditArchiveCalculationAsync(ReportPeriod period, CancellationToken cancellationToken = default, bool forceReload = false);
    Task<CalculationAuditReport> AuditArchiveCalculationFromSnapshotAsync(SteampowerCalculationRunSnapshot snapshot, CancellationToken cancellationToken = default);
    Task<PointStateAuditReport> AuditArchivePointStateAsync(ReportPeriod period, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DailyMeasurementDto>> LoadDailyMeasurementsAsync(ReportPeriod period, CancellationToken cancellationToken = default, bool forceReload = false);
    Task<IReadOnlyList<DailyMeasurementDto>> LoadDailyMeasurementsFromSnapshotAsync(SteampowerCalculationRunSnapshot snapshot, CancellationToken cancellationToken = default);
    Task SaveArchiveTreeAsync(IReadOnlyList<MeasurementNodeDto> nodes, ReportPeriod period, CancellationToken cancellationToken = default);
    Task<int> DeleteArchiveTreeAsync(ReportPeriod period, CancellationToken cancellationToken = default);
    Task<int> DeleteArchiveTreeDataAsync(ReportPeriod period, CancellationToken cancellationToken = default);
    Task ClearCalculationCacheAsync(CancellationToken cancellationToken = default);
    Task ClearPeriodCalculationCacheAsync(ReportPeriod period, CancellationToken cancellationToken = default);
    Task SaveInputAsync(int id, DateTime date, double value, DataType data, CancellationToken cancellationToken = default);
}
