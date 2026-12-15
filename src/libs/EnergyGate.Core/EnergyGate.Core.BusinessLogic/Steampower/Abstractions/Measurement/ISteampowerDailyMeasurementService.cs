using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Abstractions;

public interface ISteampowerDailyMeasurementService
{
    Task<IReadOnlyList<DailyMeasurementDto>> LoadDailyMeasurementsAsync(
        ReportPeriod period,
        CancellationToken cancellationToken = default,
        bool forceReload = false);
    Task<IReadOnlyList<DailyMeasurementDto>> LoadDailyMeasurementsFromSnapshotAsync(
        SteampowerCalculationRunSnapshot snapshot,
        CancellationToken cancellationToken = default);
}
