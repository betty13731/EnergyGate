using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Abstractions;

public interface ISteampowerWorkspaceService
{
    Task<(IReadOnlyList<MeasurementNodeDto> Workspace, IReadOnlyList<MeasurementNodeDto> Templates)> LoadWorkspaceDataAsync(
        ReportPeriod period,
        CancellationToken cancellationToken = default,
        bool forceReload = false,
        bool saveNewArchive = true,
        CalculationStructureChoice structureChoice = CalculationStructureChoice.ArchivedTree);
    Task<(IReadOnlyList<MeasurementNodeDto> Workspace, IReadOnlyList<MeasurementNodeDto> Templates)> LoadWorkspaceDataFromSnapshotAsync(
        SteampowerCalculationRunSnapshot snapshot,
        bool saveNewArchive = true,
        CancellationToken cancellationToken = default);
}
