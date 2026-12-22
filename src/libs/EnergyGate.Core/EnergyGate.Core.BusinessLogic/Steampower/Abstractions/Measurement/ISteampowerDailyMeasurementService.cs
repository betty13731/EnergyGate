using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Abstractions;

public interface ISteampowerDailyMeasurementService
{
    Task<IReadOnlyList<DailyMeasurementDto>> LoadDailyMeasurementsFromSnapshotAsync(
        CalculationSnapshot snapshot,
        CancellationToken cancellationToken = default);
}
