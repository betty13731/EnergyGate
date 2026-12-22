using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;
using EnergyGate.Common.Enums;

namespace EnergyGate.Core.BusinessLogic.Abstractions;

/// <summary>Операции расчётов, архивов и измерений Steampower.</summary>
public interface ISteampowerBusinessService
{
    Task<SteampowerPeriodPrecheckResult> PrecheckPeriodAsync(ReportPeriod period, CancellationToken cancellationToken = default);
    Task<CalculationSnapshot> CreateCalculationRunSnapshotAsync(
        ReportPeriod period,
        CalculationStructureChoice structureChoice,
        CancellationToken cancellationToken = default);
    Task LoadCurrentCalculationRunDataAsync(
        CalculationSnapshot snapshot,
        CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<MeasurementNodeDto> Workspace, IReadOnlyList<MeasurementNodeDto> Templates)> LoadWorkspaceDataFromSnapshotAsync(CalculationSnapshot snapshot, bool saveNewArchive = true, CancellationToken cancellationToken = default);
    Task<CalculationAuditReport> AuditArchiveCalculationFromSnapshotAsync(CalculationSnapshot snapshot, CancellationToken cancellationToken = default);
    Task<PointStateAuditReport> AuditArchivePointStateAsync(ReportPeriod period, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DailyMeasurementDto>> LoadDailyMeasurementsFromSnapshotAsync(CalculationSnapshot snapshot, CancellationToken cancellationToken = default);
    Task<InputWorkspace> LoadInputWorkspaceAsync(ReportPeriod period, CancellationToken cancellationToken = default);
    Task SaveInputAsync(int id, DateTime date, double value, DataType data, CancellationToken cancellationToken = default);
}
