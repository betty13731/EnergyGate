namespace EnergyGate.Core.BusinessLogic.Services;

internal static class SteampowerPeriodHelper
{
    public static (DateTime MonthStart, DateTime LastDay, DateTime EndExclusive) GetBounds(
        EnergyGate.Core.BusinessLogic.Steampower.ReportPeriod period)
    {
        var monthStart = new DateTime(period.Date.Year, period.Date.Month, 1);
        var lastDay = period.Date.Date < monthStart.AddMonths(1).AddDays(-1)
            ? period.Date.Date
            : monthStart.AddMonths(1).AddDays(-1);
        return (monthStart, lastDay, lastDay.AddDays(1));
    }
}