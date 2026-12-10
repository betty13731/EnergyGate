using EnergyGate.Core.BusinessLogic.Contracts;

namespace EnergyGate.Core.BusinessLogic.Services;

internal record SteampowerWorkspaceCacheEntry(IReadOnlyList<MeasurementNodeDto> Workspace);
