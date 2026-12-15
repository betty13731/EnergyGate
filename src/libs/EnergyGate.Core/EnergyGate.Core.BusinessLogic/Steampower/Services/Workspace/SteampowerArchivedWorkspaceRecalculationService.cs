using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Services;

public class SteampowerArchivedWorkspaceRecalculationService(
    ISteampowerWorkspaceDataService workspaceDataService,
    ISteampowerArchiveComparisonService archiveComparisonService) : ISteampowerArchivedWorkspaceRecalculationService
{
    public SteampowerCalculationRunReconciliation Reconcile(SteampowerCalculationRunSnapshot snapshot)
    {
        if (snapshot.Reconciliation is { } existing) return existing;
        if (!snapshot.ArchiveFound) throw new InvalidOperationException("Нельзя сверить отсутствующий архив.");
        if (!snapshot.MeasurementsLoaded) throw new InvalidOperationException("Входные показания расчётного запуска не загружены.");

        var nodes = snapshot.ArchivedWorkspace.Select(SteampowerWorkspaceMapper.CloneNode).ToList();
        var points = snapshot.DevicePoints;
        var archivedValues = nodes.ToDictionary(node => node.Id, archiveComparisonService.CaptureAuditValues);
        var pointStateChanges = archiveComparisonService.CompareArchivedPointState(nodes, points);
        workspaceDataService.LoadDeviceOrder(points, nodes);
        if (pointStateChanges.Count > 0)
            workspaceDataService.ApplyCurrentDeviceMetadataToArchivedNodes(points, nodes);
        workspaceDataService.LoadCurrentPointDataFromSnapshot(nodes, snapshot.Period, snapshot);
        workspaceDataService.ResetDerivedValues(nodes);
        CalculationEngine.ApplyDerivedValues(nodes);

        var comparison = archiveComparisonService.CompareRecalculatedArchive(nodes, archivedValues);
        var reconciliation = new SteampowerCalculationRunReconciliation(
            nodes.Select(SteampowerWorkspaceMapper.CloneNode).ToList(),
            pointStateChanges,
            comparison.HasCalculationChanges,
            comparison.Rows);
        snapshot.Reconciliation = reconciliation;
        return reconciliation;
    }
}
