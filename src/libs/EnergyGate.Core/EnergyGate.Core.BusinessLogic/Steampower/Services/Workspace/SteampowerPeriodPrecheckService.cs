using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Services;

public class SteampowerPeriodPrecheckService(
    IArchiveDataService archiveDataService,
    ISteampowerCalculationCache calculationCache) : ISteampowerPeriodPrecheckService
{
    private static readonly TimeSpan DailyCacheLifetime = TimeSpan.FromMinutes(1);

    public async Task<SteampowerPeriodPrecheckResult> PrecheckPeriodAsync(
        ReportPeriod period,
        CancellationToken cancellationToken = default)
    {
        var archiveTask = archiveDataService.ArchiveExistsAsync(period.Choice, period.Date, cancellationToken);
        var archivedWorkspaceTask = calculationCache.TryGetPermanentAsync<SteampowerWorkspaceCacheEntry>(
            SteampowerCacheKeys.ArchivedWorkspace(period), cancellationToken);
        var calculatedWorkspaceTask = calculationCache.TryGetPermanentAsync<SteampowerWorkspaceCacheEntry>(
            SteampowerCacheKeys.CalculatedWorkspace(period), cancellationToken);
        var currentWorkspaceTask = calculationCache.TryGetPermanentAsync<SteampowerWorkspaceCacheEntry>(
            SteampowerCacheKeys.CurrentTreeWorkspace(period), cancellationToken);
        var dailyMeasurementsTask = calculationCache.TryGetAsync<List<DailyMeasurementDto>>(
            SteampowerCacheKeys.DailyMeasurements(period), DailyCacheLifetime, cancellationToken);
        var auditTask = calculationCache.TryGetPermanentAsync<CalculationAuditReport>(
            SteampowerCacheKeys.GetAudit(period), cancellationToken);
        var pointStateTask = calculationCache.TryGetPermanentAsync<PointStateAuditReport>(
            SteampowerCacheKeys.PointStateAudit(period), cancellationToken);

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
}
