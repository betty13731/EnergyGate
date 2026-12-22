using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;
using EnergyGate.Common.Enums;
using DailyMeasurement = EnergyGate.Core.BusinessLogic.Contracts.DailyMeasurementDto;

namespace EnergyGate.Core.BusinessLogic.Services;

/// <summary>
/// Фасад операций расчёта, архива и измерений Steampower.
/// </summary>
public class SteampowerBusinessService : ISteampowerBusinessService
{
    private readonly ISteampowerDailyMeasurementService _dailyMeasurementService;
    private readonly ISteampowerCalculationAuditService _calculationAuditService;
    private readonly ISteampowerWorkspaceService _workspaceService;
    private readonly ISteampowerPeriodPrecheckService _periodPrecheckService;
    private readonly ISteampowerInputService _inputService;
    private readonly ISteampowerWorkspaceDataService _workspaceDataService;
    public SteampowerBusinessService(
        ISteampowerDailyMeasurementService dailyMeasurementService,
        ISteampowerCalculationAuditService calculationAuditService,
        ISteampowerWorkspaceService workspaceService,
        ISteampowerPeriodPrecheckService periodPrecheckService,
        ISteampowerInputService inputService,
        ISteampowerWorkspaceDataService workspaceDataService)
    {
        _dailyMeasurementService = dailyMeasurementService;
        _calculationAuditService = calculationAuditService;
        _workspaceService = workspaceService;
        _periodPrecheckService = periodPrecheckService;
        _inputService = inputService;
        _workspaceDataService = workspaceDataService;
    }

    public Task<CalculationSnapshot> CreateCalculationRunSnapshotAsync(
        ReportPeriod period,
        CalculationStructureChoice structureChoice,
        CancellationToken cancellationToken = default) =>
        _workspaceDataService.CreateCalculationRunSnapshotAsync(period, structureChoice, cancellationToken);

    public Task LoadCurrentCalculationRunDataAsync(
        CalculationSnapshot snapshot,
        CancellationToken cancellationToken = default) =>
        _workspaceDataService.LoadCurrentCalculationRunDataAsync(snapshot, cancellationToken);

    public Task<SteampowerPeriodPrecheckResult> PrecheckPeriodAsync(ReportPeriod period, CancellationToken cancellationToken = default) =>
        _periodPrecheckService.PrecheckPeriodAsync(period, cancellationToken);

    public Task<(IReadOnlyList<MeasurementNodeDto> Workspace, IReadOnlyList<MeasurementNodeDto> Templates)> LoadWorkspaceDataFromSnapshotAsync(
        CalculationSnapshot snapshot, bool saveNewArchive = true, CancellationToken cancellationToken = default) =>
        _workspaceService.LoadWorkspaceDataFromSnapshotAsync(snapshot, saveNewArchive, cancellationToken);

    public Task<PointStateAuditReport> AuditArchivePointStateAsync(
        ReportPeriod period,
        CancellationToken cancellationToken = default)
        => _calculationAuditService.AuditArchivePointStateAsync(period, cancellationToken);

    public Task<CalculationAuditReport> AuditArchiveCalculationFromSnapshotAsync(
        CalculationSnapshot snapshot,
        CancellationToken cancellationToken = default) =>
        _calculationAuditService.AuditArchiveCalculationFromSnapshotAsync(snapshot, cancellationToken);

    public Task<IReadOnlyList<DailyMeasurement>> LoadDailyMeasurementsFromSnapshotAsync(
        CalculationSnapshot snapshot,
        CancellationToken cancellationToken = default) =>
        _dailyMeasurementService.LoadDailyMeasurementsFromSnapshotAsync(snapshot, cancellationToken);

    public Task<InputWorkspace> LoadInputWorkspaceAsync(ReportPeriod period, CancellationToken cancellationToken = default) =>
        _workspaceDataService.LoadInputWorkspaceAsync(period, cancellationToken);

    public Task SaveInputAsync(int id, DateTime date, double value, DataType data, CancellationToken cancellationToken = default) =>
        _inputService.SaveInputAsync(id, date, value, data, cancellationToken);

}
