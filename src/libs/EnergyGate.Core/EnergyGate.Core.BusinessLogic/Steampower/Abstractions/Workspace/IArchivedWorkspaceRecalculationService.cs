using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Abstractions;

public interface IArchivedWorkspaceRecalculationService
{
    CalculationReconciliation Reconcile(CalculationSnapshot snapshot);
}
