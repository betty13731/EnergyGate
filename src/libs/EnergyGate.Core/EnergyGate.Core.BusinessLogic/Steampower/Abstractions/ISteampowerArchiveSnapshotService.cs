using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Abstractions;

public interface ISteampowerArchiveSnapshotService
{
    Task SaveArchiveSnapshotAsync(IReadOnlyList<MeasurementNodeDto> nodes, ReportPeriod period, CancellationToken cancellationToken);
    Task ReplaceArchiveTreeAsync(IReadOnlyList<MeasurementNodeDto> nodes, ReportPeriod period, CancellationToken cancellationToken = default);
    Task<int> DeleteArchiveTreeAsync(ReportPeriod period, CancellationToken cancellationToken = default);
    Task<int> DeleteArchiveTreeDataAsync(ReportPeriod period, CancellationToken cancellationToken = default);
    Task ClearCalculationCacheAsync(CancellationToken cancellationToken = default);
    Task ClearPeriodCalculationCacheAsync(ReportPeriod period, CancellationToken cancellationToken = default);
}