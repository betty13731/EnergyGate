using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Abstractions;

public interface ISteampowerArchiveComparisonService
{
    IReadOnlyList<PointStateAuditRow> CompareArchivedPointState(
        IEnumerable<MeasurementNodeDto> archivedNodes,
        IEnumerable<SteampowerDevicePoint> currentPoints);

    Dictionary<string, double?> CaptureAuditValues(MeasurementNodeDto node);

    bool HasArchiveCalculationChanges(
        IEnumerable<MeasurementNodeDto> recalculated,
        IReadOnlyDictionary<int, Dictionary<string, double?>> archivedValues);

    IReadOnlyList<CalculationAuditRow> ComparePointPeriodMeasurements(
        IReadOnlyList<MeasurementNodeDto> nodes,
        IReadOnlyDictionary<int, Dictionary<string, double?>> archivedValues);

    IReadOnlyList<CalculationAuditRow> CompareRecalculatedValues(
        IEnumerable<MeasurementNodeDto> nodes,
        IReadOnlyDictionary<int, Dictionary<string, double?>> archivedValues);
}