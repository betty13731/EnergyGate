using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Abstractions;

public interface ISteampowerCalculationAuditService
{
    Task<CalculationAuditReport> AuditArchiveCalculationFromSnapshotAsync(
        CalculationSnapshot snapshot,
        CancellationToken cancellationToken = default);
}
