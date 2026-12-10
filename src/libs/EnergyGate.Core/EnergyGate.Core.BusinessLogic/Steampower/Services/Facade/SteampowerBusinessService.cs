using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;
using EnergyGate.Common.Enums;
using MeasurementNode = EnergyGate.Core.BusinessLogic.Contracts.MeasurementNodeDto;
using DailyMeasurement = EnergyGate.Core.BusinessLogic.Contracts.DailyMeasurementDto;

namespace EnergyGate.Core.BusinessLogic.Services;

/// <summary>
/// Фасад операций расчёта, архива и измерений Steampower.
/// </summary>
public class SteampowerBusinessService : ISteampowerBusinessService
{
    private readonly IArchiveDataService _archiveDataService;
    private readonly ISteampowerDailyMeasurementService _dailyMeasurementService;
    private readonly ISteampowerArchiveSnapshotService _archiveSnapshotService;
    private readonly ISteampowerCalculationAuditService _calculationAuditService;
    private readonly ISteampowerWorkspaceService _workspaceService;
    private readonly ISteampowerPeriodPrecheckService _periodPrecheckService;
    private readonly ISteampowerInputService _inputService;
    public SteampowerBusinessService(
        IArchiveDataService archiveDataService,
        ISteampowerDailyMeasurementService dailyMeasurementService,
        ISteampowerArchiveSnapshotService archiveSnapshotService,
        ISteampowerCalculationAuditService calculationAuditService,
        ISteampowerWorkspaceService workspaceService,
        ISteampowerPeriodPrecheckService periodPrecheckService,
        ISteampowerInputService inputService)
    {
        _archiveDataService = archiveDataService;
        _dailyMeasurementService = dailyMeasurementService;
        _archiveSnapshotService = archiveSnapshotService;
        _calculationAuditService = calculationAuditService;
        _workspaceService = workspaceService;
        _periodPrecheckService = periodPrecheckService;
        _inputService = inputService;
    }

    public async Task<bool> ArchiveExistsAsync(ReportPeriod period, CancellationToken cancellationToken = default)
    {
        return await _archiveDataService.ArchiveExistsAsync(period.Choice, period.Date, cancellationToken);
    }

    public Task<SteampowerPeriodPrecheckResult> PrecheckPeriodAsync(ReportPeriod period, CancellationToken cancellationToken = default) =>
        _periodPrecheckService.PrecheckPeriodAsync(period, cancellationToken);

    public Task<(IReadOnlyList<MeasurementNodeDto> Workspace, IReadOnlyList<MeasurementNodeDto> Templates)> LoadWorkspaceDataAsync(
        ReportPeriod period,
        CancellationToken cancellationToken = default,
        bool forceReload = false,
        bool recalculateArchived = true,
        bool saveNewArchive = true,
        CalculationStructureChoice structureChoice = CalculationStructureChoice.ArchivedTree) =>
        _workspaceService.LoadWorkspaceDataAsync(
            period,
            cancellationToken,
            forceReload,
            recalculateArchived,
            saveNewArchive,
            structureChoice);

    public Task<PointStateAuditReport> AuditArchivePointStateAsync(
        ReportPeriod period,
        CancellationToken cancellationToken = default)
        => _calculationAuditService.AuditArchivePointStateAsync(period, cancellationToken);

    public Task<CalculationAuditReport> AuditArchiveCalculationAsync(
        ReportPeriod period,
        CancellationToken cancellationToken = default,
        bool forceReload = false)
        => _calculationAuditService.AuditArchiveCalculationAsync(period, cancellationToken, forceReload);

    public Task<IReadOnlyList<DailyMeasurement>> LoadDailyMeasurementsAsync(ReportPeriod period, CancellationToken cancellationToken = default, bool forceReload = false) =>
        _dailyMeasurementService.LoadDailyMeasurementsAsync(period, cancellationToken, forceReload);

    public Task SaveArchiveTreeAsync(
        IReadOnlyList<MeasurementNode> nodes,
        ReportPeriod period,
        CancellationToken cancellationToken = default) =>
        _archiveSnapshotService.ReplaceArchiveTreeAsync(nodes, period, cancellationToken);

    public Task<int> DeleteArchiveTreeAsync(ReportPeriod period, CancellationToken cancellationToken = default) =>
        _archiveSnapshotService.DeleteArchiveTreeAsync(period, cancellationToken);

    public Task<int> DeleteArchiveTreeDataAsync(ReportPeriod period, CancellationToken cancellationToken = default) =>
        _archiveSnapshotService.DeleteArchiveTreeDataAsync(period, cancellationToken);

    public Task ClearCalculationCacheAsync(CancellationToken cancellationToken = default) =>
        _archiveSnapshotService.ClearCalculationCacheAsync(cancellationToken);

    public Task ClearPeriodCalculationCacheAsync(ReportPeriod period, CancellationToken cancellationToken = default) =>
        _archiveSnapshotService.ClearPeriodCalculationCacheAsync(period, cancellationToken);

    public Task SaveInputAsync(int id, DateTime date, double value, DataType data, CancellationToken cancellationToken = default) =>
        _inputService.SaveInputAsync(id, date, value, data, cancellationToken);

}
