namespace EnergyGate.Core.BusinessLogic.Services;

internal static class SteampowerCacheKeys
{
    public static string Get(string dataType, EnergyGate.Core.BusinessLogic.Steampower.ReportPeriod period) =>
        $"{dataType}:{period.Choice}:{period.Date:yyyy-MM-dd}";

    public static string GetAudit(EnergyGate.Core.BusinessLogic.Steampower.ReportPeriod period) =>
        Get("audit-v2", period);
}