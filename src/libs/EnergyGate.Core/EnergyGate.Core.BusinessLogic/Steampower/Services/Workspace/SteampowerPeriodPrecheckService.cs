using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Services;

public class SteampowerPeriodPrecheckService(
    IArchiveDataService archiveDataService) : ISteampowerPeriodPrecheckService
{

    public async Task<SteampowerPeriodPrecheckResult> PrecheckPeriodAsync(
        ReportPeriod period,
        CancellationToken cancellationToken = default)
    {
        var frozen = await archiveDataService.GetArchiveProtectionAsync(period.Choice, period.Date, cancellationToken);
        return new SteampowerPeriodPrecheckResult(frozen.HasValue, false, false, frozen == true);
    }
}
