using System.Data.Common;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;
using EnergyGate.Common.Enums;
using MeasurementNode = EnergyGate.Core.BusinessLogic.Contracts.MeasurementNodeDto;
using DailyMeasurement = EnergyGate.Core.BusinessLogic.Contracts.DailyMeasurementDto;

namespace EnergyGate.Core.BusinessLogic.Services;

/// <summary>
/// Формирует рабочее пространство из tree_schema или arch_tree_schema,
/// загружает показания и управляет архивными снимками расчёта.
/// </summary>
public class SteampowerBusinessService : ISteampowerBusinessService
{
    private static readonly TimeSpan DailyCacheLifetime = TimeSpan.FromMinutes(1);
    private readonly ISteampowerCalculationCache _calculationCache;
    private readonly IPointDataService _pointDataService;
    private readonly IArchiveDataService _archiveDataService;
    private readonly ISteampowerDailyMeasurementService _dailyMeasurementService;
    private readonly ISteampowerArchiveSnapshotService _archiveSnapshotService;
    private readonly ISteampowerWorkspaceDataService _workspaceDataService;
    private readonly ISteampowerCalculationAuditService _calculationAuditService;
    private readonly ISteampowerArchiveComparisonService _archiveComparisonService;
    private readonly ISteampowerArchivedWorkspaceRecalculationService _archivedWorkspaceRecalculationService;
    public SteampowerBusinessService(
        IPointDataService pointDataService,
        IArchiveDataService archiveDataService,
        ISteampowerCalculationCache calculationCache,
        ISteampowerDailyMeasurementService dailyMeasurementService,
        ISteampowerArchiveSnapshotService archiveSnapshotService,
        ISteampowerWorkspaceDataService workspaceDataService,
        ISteampowerCalculationAuditService calculationAuditService,
        ISteampowerArchiveComparisonService archiveComparisonService,
        ISteampowerArchivedWorkspaceRecalculationService archivedWorkspaceRecalculationService)
    {
        _pointDataService = pointDataService;
        _archiveDataService = archiveDataService;
        _calculationCache = calculationCache;
        _dailyMeasurementService = dailyMeasurementService;
        _archiveSnapshotService = archiveSnapshotService;
        _workspaceDataService = workspaceDataService;
        _calculationAuditService = calculationAuditService;
        _archiveComparisonService = archiveComparisonService;
        _archivedWorkspaceRecalculationService = archivedWorkspaceRecalculationService;
    }

    public async Task<bool> ArchiveExistsAsync(ReportPeriod period, CancellationToken cancellationToken = default)
    {
        return await _archiveDataService.ArchiveExistsAsync(period.Choice, period.Date, cancellationToken);
    }

    public async Task<SteampowerPeriodPrecheckResult> PrecheckPeriodAsync(ReportPeriod period, CancellationToken cancellationToken = default)
    {
        var archiveTask = ArchiveExistsAsync(period, cancellationToken);
        var archivedWorkspaceTask = _calculationCache.TryGetPermanentAsync<WorkspaceCacheEntry>(
            SteampowerCacheKeys.Get("archived-workspace-v4", period), cancellationToken);
        var calculatedWorkspaceTask = _calculationCache.TryGetPermanentAsync<WorkspaceCacheEntry>(
            SteampowerCacheKeys.Get("calculated-workspace-v4", period), cancellationToken);
        var currentWorkspaceTask = _calculationCache.TryGetPermanentAsync<WorkspaceCacheEntry>(
            SteampowerCacheKeys.Get("current-tree-workspace-v1", period), cancellationToken);
        var dailyMeasurementsTask = _calculationCache.TryGetAsync<List<DailyMeasurement>>(
            SteampowerCacheKeys.Get("daily-v2", period), DailyCacheLifetime, cancellationToken);
        var auditTask = _calculationCache.TryGetPermanentAsync<CalculationAuditReport>(
            SteampowerCacheKeys.GetAudit(period), cancellationToken);
        var pointStateTask = _calculationCache.TryGetPermanentAsync<PointStateAuditReport>(
            SteampowerCacheKeys.Get("point-state-audit", period), cancellationToken);

        await Task.WhenAll(
            archiveTask,
            archivedWorkspaceTask,
            calculatedWorkspaceTask,
            currentWorkspaceTask,
            dailyMeasurementsTask,
            auditTask,
            pointStateTask);

        var hasArchivedWorkspaceInCache = archivedWorkspaceTask.Result is not null
            || calculatedWorkspaceTask.Result is not null;
        var hasPeriodCache = hasArchivedWorkspaceInCache
            || currentWorkspaceTask.Result is not null
            || dailyMeasurementsTask.Result is not null
            || auditTask.Result is not null
            || pointStateTask.Result is not null;

        return new SteampowerPeriodPrecheckResult(
            archiveTask.Result,
            hasArchivedWorkspaceInCache,
            hasPeriodCache);
    }

    public async Task<(IReadOnlyList<MeasurementNode> Workspace, IReadOnlyList<MeasurementNode> Templates)> LoadWorkspaceDataAsync(
        ReportPeriod period,
        CancellationToken cancellationToken = default,
        bool forceReload = false,
        bool recalculateArchived = true,
        bool saveNewArchive = true,
        CalculationStructureChoice structureChoice = CalculationStructureChoice.ArchivedTree)
    {
        // forceReload запускает новый расчёт, иначе используется сохранённый снимок периода.
        try
        {
            var cacheName = structureChoice switch
            {
                CalculationStructureChoice.CurrentTree => "current-tree-workspace-v2",
                CalculationStructureChoice.StoredArchive => "archived-workspace-v5",
                _ => "calculated-workspace-v5"
            };
            var cacheKey = SteampowerCacheKeys.Get(cacheName, period);
            if (!forceReload && await _calculationCache.TryGetPermanentAsync<WorkspaceCacheEntry>(cacheKey, cancellationToken) is { } cached)
            {
                var cachedPoints = await _workspaceDataService.LoadDevicePointsAsync(cancellationToken);
                _workspaceDataService.LoadDeviceOrder(cachedPoints, cached.Workspace);
                CalculationEngine.PopulateSppReportValuesFromStoredValues(cached.Workspace);
                var currentTemplates = await _workspaceDataService.LoadCurrentTreeAsync(cancellationToken, templatesOnly: true);
                return (cached.Workspace, currentTemplates);
            }

            var (archived, workspace) = await _workspaceDataService.LoadWorkspaceTreeAsync(
                period,
                cancellationToken,
                forceCurrentTree: structureChoice == CalculationStructureChoice.CurrentTree);
            var points = await _workspaceDataService.LoadDevicePointsAsync(cancellationToken);
            var templates = await _workspaceDataService.LoadCurrentTreeAsync(cancellationToken, templatesOnly: true);
            if (archived)
                _workspaceDataService.ApplyCurrentPointNamesToArchivedTemplates(points, workspace);

            if (archived)
            {
                if (!recalculateArchived)
                {
                    _workspaceDataService.LoadDeviceOrder(points, workspace);
                    CalculationEngine.PopulateSppReportValuesFromStoredValues(workspace);
                    await _calculationCache.StoreAsync(cacheKey, new WorkspaceCacheEntry(workspace), cancellationToken);
                    return (workspace, templates);
                }

                var archivedValues = workspace.ToDictionary(node => node.Id, _archiveComparisonService.CaptureAuditValues);
                var pointStateChanges = _archiveComparisonService.CompareArchivedPointState(workspace, points);
                await _archivedWorkspaceRecalculationService.PrepareForRecalculationAsync(
                    workspace, points, pointStateChanges, period, cancellationToken);
                _archivedWorkspaceRecalculationService.RecalculateDerivedValues(workspace);
                var hasCalculationChanges = _archiveComparisonService.HasArchiveCalculationChanges(workspace, archivedValues);
                if (!pointStateChanges.Any(row => row.IsDifference) && !hasCalculationChanges)
                    workspace = await _workspaceDataService.LoadArchivedTreeAsync(period, cancellationToken);

            }
            else
            {
                _workspaceDataService.LoadDeviceMetadata(points, workspace);
                await _workspaceDataService.LoadCurrentPointDataAsync(workspace, period, cancellationToken);
            }

            if (archived)
                _workspaceDataService.LoadDeviceOrder(points, workspace);

            if (!archived)
                CalculationEngine.ApplyDerivedValues(workspace);
            else
                CalculationEngine.PopulateSppReportValuesFromStoredValues(workspace);
            if (!archived && saveNewArchive)
            {
                await SaveArchiveAsync(workspace, period, cancellationToken);
                await _calculationCache.StoreAsync(
                    SteampowerCacheKeys.GetAudit(period),
                    new CalculationAuditReport(period.Date, period.Choice.ToString(), true, ["Расчёт сформирован и сохранён в архив."], []),
                    cancellationToken);
            }
            await _calculationCache.StoreAsync(cacheKey, new WorkspaceCacheEntry(workspace), cancellationToken);
            return (workspace, templates);
        }
        catch (Exception exception) when (IsDatabaseException(exception))
        {
            throw new InvalidOperationException(
                "Не удалось загрузить рабочее пространство Steampower из базы данных.", exception);
        }
    }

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

    internal record WorkspaceCacheEntry(IReadOnlyList<MeasurementNode> Workspace);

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

    private Task SaveArchiveAsync(
        IReadOnlyList<MeasurementNode> nodes,
        ReportPeriod period,
        CancellationToken cancellationToken) =>
        _archiveSnapshotService.SaveArchiveSnapshotAsync(nodes, period, cancellationToken);

    public async Task SaveInputAsync(int id, DateTime date, double value, DataType data, CancellationToken cancellationToken = default)
    {
        var commandType = data switch
        {
            DataType.Power => DbCommandType.UpdatePower,
            DataType.Energy => DbCommandType.UpdateEnergy,
            _ => throw new ArgumentException($"Unsupported input type: {data}", nameof(data))
        };

        await _pointDataService.ExecuteBatchCommand(
            [new DbCommandContext(commandType, new Dictionary<string, object>
            {
                ["@id"] = id,
                ["@date"] = date,
                ["@data0"] = value
            })], cancellationToken);
    }

    private static bool IsDatabaseException(Exception exception) => exception is DbException || exception.InnerException is DbException;
}
