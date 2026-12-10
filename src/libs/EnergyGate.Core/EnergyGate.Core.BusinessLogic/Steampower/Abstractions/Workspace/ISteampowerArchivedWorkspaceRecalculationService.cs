using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Abstractions;

public interface ISteampowerArchivedWorkspaceRecalculationService
{
    Task PrepareForRecalculationAsync(
        List<MeasurementNodeDto> nodes,
        IReadOnlyList<SteampowerDevicePoint> points,
        IReadOnlyList<PointStateAuditRow> pointStateChanges,
        ReportPeriod period,
        CancellationToken cancellationToken = default);

    void RecalculateDerivedValues(List<MeasurementNodeDto> nodes);
}