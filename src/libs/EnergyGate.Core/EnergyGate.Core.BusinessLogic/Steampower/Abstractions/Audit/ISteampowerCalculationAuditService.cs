using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Abstractions;

public interface ISteampowerCalculationAuditService
{
    Task<PointStateAuditReport> AuditArchivePointStateAsync(ReportPeriod period, CancellationToken cancellationToken = default);
    Task<CalculationAuditReport> AuditArchiveCalculationFromSnapshotAsync(
        CalculationSnapshot snapshot,
        CancellationToken cancellationToken = default);
}
