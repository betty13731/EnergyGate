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
    ISteampowerArchivedWorkspaceRecalculationService archivedWorkspaceRecalculationService) : ISteampowerWorkspaceService
{
    public async Task<(IReadOnlyList<MeasurementNode> Workspace, IReadOnlyList<MeasurementNode> Templates)> LoadWorkspaceDataAsync(
        ReportPeriod period,
        CancellationToken cancellationToken = default,
        bool forceReload = false,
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

            var snapshot = await workspaceDataService.CreateCalculationRunSnapshotAsync(period, structureChoice, cancellationToken);
            await workspaceDataService.LoadCurrentCalculationRunDataAsync(snapshot, cancellationToken);
            return await LoadWorkspaceDataFromSnapshotAsync(snapshot, saveNewArchive, cancellationToken);
        }
        catch (Exception exception) when (SteampowerDatabaseExceptionHelper.IsDatabaseException(exception))
        {
            throw new InvalidOperationException(
                "Не удалось загрузить рабочее пространство Steampower из базы данных.", exception);
        }
    }

    public async Task<(IReadOnlyList<MeasurementNode> Workspace, IReadOnlyList<MeasurementNode> Templates)> LoadWorkspaceDataFromSnapshotAsync(
        SteampowerCalculationRunSnapshot snapshot,
        bool saveNewArchive,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (!snapshot.MeasurementsLoaded)
                throw new InvalidOperationException("Входные показания расчётного запуска не загружены.");

            var period = snapshot.Period;
            var structureChoice = snapshot.StructureChoice;
            var cacheKey = structureChoice switch
            {
                CalculationStructureChoice.CurrentTree => SteampowerCacheKeys.CurrentTreeWorkspace(period),
                CalculationStructureChoice.StoredArchive => SteampowerCacheKeys.ArchivedWorkspace(period),
                _ => SteampowerCacheKeys.CalculatedWorkspace(period)
            };
            var archived = snapshot.ArchiveFound && structureChoice != CalculationStructureChoice.CurrentTree;
            var recalculateArchived = structureChoice != CalculationStructureChoice.StoredArchive;
            var templates = CloneNodes(snapshot.Templates);
            var points = snapshot.DevicePoints;
            List<MeasurementNode> workspace;

            if (archived && !recalculateArchived)
            {
                workspace = CloneNodes(snapshot.ArchivedWorkspace);
                workspaceDataService.ApplyCurrentPointNamesToArchivedTemplates(points, workspace);
                workspaceDataService.LoadDeviceOrder(points, workspace);
                CalculationEngine.PopulateSppReportValuesFromStoredValues(workspace);
                await calculationCache.StoreAsync(cacheKey, new SteampowerWorkspaceCacheEntry(workspace), cancellationToken);
                return (workspace, templates);
            }

            if (archived)
            {
                var alreadyReconciled = snapshot.Reconciliation is not null;
                var reconciliation = archivedWorkspaceRecalculationService.Reconcile(snapshot);
                var hasPointChanges = reconciliation.PointStateChanges.Any(row => row.IsDifference);
                workspace = hasPointChanges || reconciliation.HasCalculationChanges
                    ? CloneNodes(reconciliation.CalculatedWorkspace)
                    : CloneNodes(snapshot.ArchivedWorkspace);
                if (!alreadyReconciled && (hasPointChanges || reconciliation.HasCalculationChanges))
                    workspaceDataService.ApplyCurrentPointNamesToArchivedTemplates(points, workspace);
                workspaceDataService.LoadDeviceOrder(points, workspace);
                CalculationEngine.PopulateSppReportValuesFromStoredValues(workspace);
            }
            else
            {
                workspace = CloneNodes(snapshot.CurrentWorkspace
                    ?? throw new InvalidOperationException("Текущая структура расчётного запуска не загружена."));
                workspaceDataService.LoadDeviceMetadata(points, workspace);
                workspaceDataService.LoadCurrentPointDataFromSnapshot(workspace, period, snapshot);
                CalculationEngine.ApplyDerivedValues(workspace);
            }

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

    private static List<MeasurementNode> CloneNodes(IEnumerable<MeasurementNode> nodes) =>
        nodes.Select(SteampowerWorkspaceMapper.CloneNode).ToList();
}
