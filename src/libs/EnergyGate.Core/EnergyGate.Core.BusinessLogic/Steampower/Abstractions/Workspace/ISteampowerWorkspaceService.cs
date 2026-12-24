using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Abstractions;

public interface ISteampowerWorkspaceService
{
    Task<(IReadOnlyList<MeasurementNodeDto> Workspace, IReadOnlyList<MeasurementNodeDto> Templates)> LoadWorkspaceDataFromSnapshotAsync(
        CalculationSnapshot snapshot,
        CancellationToken cancellationToken = default,
        bool applyConventionalCalculation = true);
}
