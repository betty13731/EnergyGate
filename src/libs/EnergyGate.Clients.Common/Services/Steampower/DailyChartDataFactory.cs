using EnergyGate.Clients.Common.ViewModels.Steampower;

namespace EnergyGate.Clients.Common.Services.Steampower;

public static class DailyChartDataFactory
{
    public static DailyChartData? Create(
        string title,
        DateTime startDate,
        DateTime endDate,
        IEnumerable<DailyMeasurementViewModel> rows)
    {
        var rowsByDate = rows.ToDictionary(row => row.Date.Date);
        var points = Enumerable.Range(0, (endDate.Date - startDate.Date).Days + 1)
            .Select(offset =>
            {
                var date = startDate.Date.AddDays(offset);
                rowsByDate.TryGetValue(date, out var row);
                return new DailyChartPoint(date, row?.ArchiveProfile, row?.MeterConsumption, row?.CalculatedConsumption);
            })
            .ToArray();
        if (points.Length == 0 || points.All(point =>
            !point.ArchiveProfile.HasValue && !point.MeterConsumption.HasValue && !point.CalculatedConsumption.HasValue))
            return null;

        return new DailyChartData(title, points);
    }
}
