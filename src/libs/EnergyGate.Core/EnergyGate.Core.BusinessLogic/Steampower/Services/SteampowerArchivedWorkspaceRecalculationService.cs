using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Services;

public class SteampowerArchivedWorkspaceRecalculationService(
    ISteampowerWorkspaceDataService workspaceDataService) : ISteampowerArchivedWorkspaceRecalculationService
{
    public async Task PrepareForRecalculationAsync(
        List<MeasurementNodeDto> nodes,
        IReadOnlyList<SteampowerDevicePoint> points,
        IReadOnlyList<PointStateAuditRow> pointStateChanges,
        ReportPeriod period,
        CancellationToken cancellationToken = default)
    {
        workspaceDataService.LoadDeviceOrder(points, nodes);
        if (pointStateChanges.Count > 0)
            workspaceDataService.ApplyCurrentDeviceMetadataToArchivedNodes(points, nodes);
        await workspaceDataService.LoadCurrentPointDataAsync(nodes, period, cancellationToken);
    }

    public void RecalculateDerivedValues(List<MeasurementNodeDto> nodes)
    {
        workspaceDataService.ResetDerivedValues(nodes);
        CalculationEngine.ApplyDerivedValues(nodes);
    }
}