using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Services;

public class SteampowerArchiveSnapshotService(
    IArchiveDataService archiveDataService,
    ISteampowerCalculationCache calculationCache) : ISteampowerArchiveSnapshotService
{
    public Task SaveArchiveSnapshotAsync(
        IReadOnlyList<MeasurementNodeDto> nodes,
        ReportPeriod period,
        CancellationToken cancellationToken) =>
        archiveDataService.SaveArchiveSnapshotAsync(
            period.Choice,
            period.Date,
            nodes.Select(SteampowerWorkspaceMapper.CreateArchiveTreeDataRow).ToList(),
            cancellationToken);

    public async Task ReplaceArchiveTreeAsync(
        IReadOnlyList<MeasurementNodeDto> nodes,
        ReportPeriod period,
        CancellationToken cancellationToken = default)
    {
        if (nodes.Count == 0)
            throw new InvalidOperationException("Нет строк расчёта для сохранения в архив.");

        var rows = nodes.Select(SteampowerWorkspaceMapper.CreateArchiveTreeDataRow).ToList();
        await archiveDataService.ReplaceArchiveTreeAsync(period.Choice, period.Date, rows, cancellationToken);
        await ClearPeriodCalculationCacheAsync(period, cancellationToken);
        var entry = new SteampowerBusinessService.WorkspaceCacheEntry(nodes);
        await calculationCache.StoreAsync(
            SteampowerCacheKeys.Get("archived-workspace-v4", period), entry, cancellationToken);
        await calculationCache.StoreAsync(
            SteampowerCacheKeys.Get("calculated-workspace-v4", period), entry, cancellationToken);
    }

    public async Task<int> DeleteArchiveTreeAsync(ReportPeriod period, CancellationToken cancellationToken = default)
    {
        var deleted = await DeleteArchiveTreeDataAsync(period, cancellationToken);
        await ClearPeriodCalculationCacheAsync(period, cancellationToken);
        return deleted;
    }

    public Task<int> DeleteArchiveTreeDataAsync(ReportPeriod period, CancellationToken cancellationToken = default) =>
        archiveDataService.DeleteArchiveSnapshotAsync(period.Choice, period.Date, cancellationToken);

    public Task ClearCalculationCacheAsync(CancellationToken cancellationToken = default) =>
        calculationCache.ClearAllAsync(cancellationToken);

    public Task ClearPeriodCalculationCacheAsync(ReportPeriod period, CancellationToken cancellationToken = default) =>
        calculationCache.RemoveAsync(
        [
            SteampowerCacheKeys.Get("current-tree-workspace-v1", period),
            SteampowerCacheKeys.Get("archived-workspace-v4", period),
            SteampowerCacheKeys.Get("calculated-workspace-v4", period),
            SteampowerCacheKeys.Get("daily-v2", period),
            SteampowerCacheKeys.GetAudit(period),
            SteampowerCacheKeys.Get("point-state-audit", period)
        ], cancellationToken);
}