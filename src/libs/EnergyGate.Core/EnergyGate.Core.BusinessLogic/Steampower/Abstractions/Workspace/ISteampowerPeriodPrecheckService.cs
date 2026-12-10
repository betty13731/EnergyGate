using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Abstractions;

public interface ISteampowerPeriodPrecheckService
{
    Task<SteampowerPeriodPrecheckResult> PrecheckPeriodAsync(
        ReportPeriod period,
        CancellationToken cancellationToken = default);
}
