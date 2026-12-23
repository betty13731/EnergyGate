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
        var header = await archiveDataService.GetArchiveHeaderAsync(period.Choice, period.Date, cancellationToken);
        return new SteampowerPeriodPrecheckResult(header.HasValue, false, false, header?.IsFrozen == true)
        {
            DateF = header?.DateF
        };
    }
}
