using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Services;

public class ArchivedWorkspaceRecalculationService(
    ISteampowerWorkspaceDataService workspaceDataService,
    IArchiveComparisonService archiveComparisonService) : IArchivedWorkspaceRecalculationService
{
    public CalculationReconciliation Reconcile(CalculationSnapshot snapshot)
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
        if (snapshot.UnifiedCalculation)
        {
            var tree = UnifiedCalculationEngine.Calculate(UnifiedCalculationWorkspace.FromUnifiedTree(nodes));
            if (tree.Count == 0) throw new InvalidOperationException("В архиве отсутствует единое дерево расчёта.");
            var meters = nodes.Where(n => n.Type == ObjectType.Point &&
                n.DocId is DocumentType.Points or DocumentType.None).ToList();
            var rows = archiveComparisonService.CompareRecalculatedArchive(meters, archivedValues).Rows.ToList();
            var stored = snapshot.ArchivedWorkspace.ToDictionary(n => n.Id);
            foreach (var node in tree)
            {
                var old = stored[node.Id];
                if (node.Type == ObjectType.Point) Compare(nameof(node.Ap), old.Ap, node.Ap);
                Compare(nameof(node.ApPPlus), old.ApPPlus, node.ApPPlus);
                Compare(nameof(node.ApPMinus), old.ApPMinus, node.ApPMinus);
                Compare(nameof(node.BalP), old.BalP, node.BalP);
                if (node.DocId == DocumentType.BalanceTotal) Compare(nameof(node.ApP), old.ApP, node.TotalValue);

                void Compare(string field, double? saved, double? value) =>
                    rows.Add(new CalculationAuditRow(node.Id, node.Name, node.DocId.ToString(),
                        field, saved, value, value - saved));
            }
            return snapshot.Reconciliation = new CalculationReconciliation(
                tree.Concat(meters).ToList(), pointStateChanges, rows.Any(r => r.IsDifference), rows);
        }
        CalculationEngine.ApplyDerivedValues(nodes);

        var comparison = archiveComparisonService.CompareRecalculatedArchive(nodes, archivedValues);
        var reconciliation = new CalculationReconciliation(
            nodes.Select(SteampowerWorkspaceMapper.CloneNode).ToList(),
            pointStateChanges,
            comparison.HasCalculationChanges,
            comparison.Rows);
        snapshot.Reconciliation = reconciliation;
        return reconciliation;
    }
}
