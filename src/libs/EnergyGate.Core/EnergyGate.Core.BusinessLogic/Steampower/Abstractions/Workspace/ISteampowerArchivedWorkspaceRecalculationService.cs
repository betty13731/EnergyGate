using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Abstractions;

public interface ISteampowerArchivedWorkspaceRecalculationService
{
    SteampowerCalculationRunReconciliation Reconcile(SteampowerCalculationRunSnapshot snapshot);
}
