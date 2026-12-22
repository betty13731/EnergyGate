using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Abstractions;

public interface IArchiveSnapshotService
{
    Task SetArchiveFrozenAsync(ReportPeriod period, bool frozen, CancellationToken cancellationToken);
    Task SaveArchiveSnapshotAsync(IReadOnlyList<MeasurementNodeDto> nodes, ReportPeriod period, CancellationToken cancellationToken);
    Task ReplaceArchiveTreeAsync(IReadOnlyList<MeasurementNodeDto> nodes, ReportPeriod period, CancellationToken cancellationToken = default);
}
