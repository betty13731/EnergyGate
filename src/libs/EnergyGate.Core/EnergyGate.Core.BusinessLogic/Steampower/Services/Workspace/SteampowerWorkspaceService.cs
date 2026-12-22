using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;
using MeasurementNode = EnergyGate.Core.BusinessLogic.Contracts.MeasurementNodeDto;

namespace EnergyGate.Core.BusinessLogic.Services;

public class SteampowerWorkspaceService(
    IArchiveSnapshotService archiveSnapshotService,
    ISteampowerWorkspaceDataService workspaceDataService,
    IArchivedWorkspaceRecalculationService archivedWorkspaceRecalculationService) : ISteampowerWorkspaceService
{
    public async Task<(IReadOnlyList<MeasurementNode> Workspace, IReadOnlyList<MeasurementNode> Templates)> LoadWorkspaceDataFromSnapshotAsync(
        CalculationSnapshot snapshot,
        bool saveNewArchive,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (!snapshot.MeasurementsLoaded)
                throw new InvalidOperationException("Входные показания расчётного запуска не загружены.");

            var period = snapshot.Period;
            var structureChoice = snapshot.StructureChoice;
            var archived = snapshot.ArchiveFound && structureChoice != CalculationStructureChoice.CurrentTree;
            var recalculateArchived = structureChoice != CalculationStructureChoice.StoredArchive;
            var templates = snapshot.Templates.Select(SteampowerWorkspaceMapper.CloneNode).ToList();
            var points = snapshot.DevicePoints;
            List<MeasurementNode> workspace;

            if (archived && !recalculateArchived)
            {
                workspace = snapshot.ArchivedWorkspace.Select(SteampowerWorkspaceMapper.CloneNode).ToList();
                workspaceDataService.ApplyCurrentPointNamesToArchivedTemplates(points, workspace);
                workspaceDataService.LoadDeviceOrder(points, workspace);
                CalculationEngine.PopulateSppReportValuesFromStoredValues(workspace);
                return (workspace, templates);
            }

            if (archived)
            {
                var alreadyReconciled = snapshot.Reconciliation is not null;
                var reconciliation = archivedWorkspaceRecalculationService.Reconcile(snapshot);
                var hasPointChanges = reconciliation.PointStateChanges.Any(row => row.IsDifference);
                workspace = hasPointChanges || reconciliation.HasCalculationChanges
                    ? reconciliation.CalculatedWorkspace.Select(SteampowerWorkspaceMapper.CloneNode).ToList()
                    : snapshot.ArchivedWorkspace.Select(SteampowerWorkspaceMapper.CloneNode).ToList();
                if (!alreadyReconciled && (hasPointChanges || reconciliation.HasCalculationChanges))
                    workspaceDataService.ApplyCurrentPointNamesToArchivedTemplates(points, workspace);
                workspaceDataService.LoadDeviceOrder(points, workspace);
                CalculationEngine.PopulateSppReportValuesFromStoredValues(workspace);
            }
            else
            {
                workspace = (snapshot.CurrentWorkspace
                    ?? throw new InvalidOperationException("Текущая структура расчётного запуска не загружена."))
                    .Select(SteampowerWorkspaceMapper.CloneNode).ToList();
                workspaceDataService.LoadDeviceMetadata(points, workspace);
                workspaceDataService.LoadCurrentPointDataFromSnapshot(workspace, period, snapshot);
                CalculationEngine.ApplyDerivedValues(workspace);
            }

            if (!archived && saveNewArchive)
            {
                await archiveSnapshotService.SaveArchiveSnapshotAsync(workspace, period, cancellationToken);
            }

            return (workspace, templates);
        }
        catch (Exception exception) when (DatabaseExceptionHelper.IsDatabaseException(exception))
        {
            throw new InvalidOperationException(
                "Не удалось загрузить рабочее пространство Steampower из базы данных.", exception);
        }
    }
}
