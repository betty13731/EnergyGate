using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;
using MeasurementNode = EnergyGate.Core.BusinessLogic.Contracts.MeasurementNodeDto;

namespace EnergyGate.Core.BusinessLogic.Services;

public class SteampowerWorkspaceService(
    ISteampowerCalculationCache calculationCache,
    ISteampowerArchiveSnapshotService archiveSnapshotService,
    ISteampowerWorkspaceDataService workspaceDataService,
    ISteampowerArchiveComparisonService archiveComparisonService,
    ISteampowerArchivedWorkspaceRecalculationService archivedWorkspaceRecalculationService) : ISteampowerWorkspaceService
{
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
            var cacheKey = structureChoice switch
            {
                CalculationStructureChoice.CurrentTree => SteampowerCacheKeys.CurrentTreeWorkspace(period),
                CalculationStructureChoice.StoredArchive => SteampowerCacheKeys.ArchivedWorkspace(period),
                _ => SteampowerCacheKeys.CalculatedWorkspace(period)
            };
            if (!forceReload && await calculationCache.TryGetPermanentAsync<SteampowerWorkspaceCacheEntry>(cacheKey, cancellationToken) is { } cached)
            {
                var cachedPoints = await workspaceDataService.LoadDevicePointsAsync(cancellationToken);
                workspaceDataService.LoadDeviceOrder(cachedPoints, cached.Workspace);
                CalculationEngine.PopulateSppReportValuesFromStoredValues(cached.Workspace);
                var currentTemplates = await workspaceDataService.LoadCurrentTreeAsync(cancellationToken, templatesOnly: true);
                return (cached.Workspace, currentTemplates);
            }

            var (archived, workspace) = await workspaceDataService.LoadWorkspaceTreeAsync(
                period,
                cancellationToken,
                forceCurrentTree: structureChoice == CalculationStructureChoice.CurrentTree);
            var points = await workspaceDataService.LoadDevicePointsAsync(cancellationToken);
            var templates = await workspaceDataService.LoadCurrentTreeAsync(cancellationToken, templatesOnly: true);
            if (archived)
                workspaceDataService.ApplyCurrentPointNamesToArchivedTemplates(points, workspace);

            if (archived)
            {
                if (!recalculateArchived)
                {
                    workspaceDataService.LoadDeviceOrder(points, workspace);
                    CalculationEngine.PopulateSppReportValuesFromStoredValues(workspace);
                    await calculationCache.StoreAsync(cacheKey, new SteampowerWorkspaceCacheEntry(workspace), cancellationToken);
                    return (workspace, templates);
                }

                var archivedValues = workspace.ToDictionary(node => node.Id, archiveComparisonService.CaptureAuditValues);
                var pointStateChanges = archiveComparisonService.CompareArchivedPointState(workspace, points);
                await archivedWorkspaceRecalculationService.PrepareForRecalculationAsync(
                    workspace, points, pointStateChanges, period, cancellationToken);
                archivedWorkspaceRecalculationService.RecalculateDerivedValues(workspace);
                var hasCalculationChanges = archiveComparisonService.HasArchiveCalculationChanges(workspace, archivedValues);
                if (!pointStateChanges.Any(row => row.IsDifference) && !hasCalculationChanges)
                    workspace = await workspaceDataService.LoadArchivedTreeAsync(period, cancellationToken);

            }
            else
            {
                workspaceDataService.LoadDeviceMetadata(points, workspace);
                await workspaceDataService.LoadCurrentPointDataAsync(workspace, period, cancellationToken);
            }

            if (archived)
                workspaceDataService.LoadDeviceOrder(points, workspace);

            if (!archived)
                CalculationEngine.ApplyDerivedValues(workspace);
            else
                CalculationEngine.PopulateSppReportValuesFromStoredValues(workspace);
            if (!archived && saveNewArchive)
            {
                await archiveSnapshotService.SaveArchiveSnapshotAsync(workspace, period, cancellationToken);
                await calculationCache.StoreAsync(
                    SteampowerCacheKeys.GetAudit(period),
                    new CalculationAuditReport(period.Date, period.Choice.ToString(), true, ["Расчёт сформирован и сохранён в архив."], []),
                    cancellationToken);
            }
            await calculationCache.StoreAsync(cacheKey, new SteampowerWorkspaceCacheEntry(workspace), cancellationToken);
            return (workspace, templates);
        }
        catch (Exception exception) when (SteampowerDatabaseExceptionHelper.IsDatabaseException(exception))
        {
            throw new InvalidOperationException(
                "Не удалось загрузить рабочее пространство Steampower из базы данных.", exception);
        }
    }
}
