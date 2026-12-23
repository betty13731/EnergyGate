using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Abstractions;

public interface IArchiveSnapshotService
{
    Task SetArchiveFrozenAsync(ReportPeriod period, bool frozen, CancellationToken cancellationToken);
    Task<DateTime> SaveArchiveSnapshotAsync(IReadOnlyList<MeasurementNodeDto> nodes, ReportPeriod period, CancellationToken cancellationToken);
}
