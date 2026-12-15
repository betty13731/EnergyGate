using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Abstractions;

public interface ISteampowerArchiveComparisonService
{
    IReadOnlyList<PointStateAuditRow> CompareArchivedPointState(
        IEnumerable<MeasurementNodeDto> archivedNodes,
        IEnumerable<SteampowerDevicePoint> currentPoints);

    Dictionary<string, double?> CaptureAuditValues(MeasurementNodeDto node);

    (IReadOnlyList<CalculationAuditRow> Rows, bool HasCalculationChanges) CompareRecalculatedArchive(
        IEnumerable<MeasurementNodeDto> nodes,
        IReadOnlyDictionary<int, Dictionary<string, double?>> archivedValues);
}
