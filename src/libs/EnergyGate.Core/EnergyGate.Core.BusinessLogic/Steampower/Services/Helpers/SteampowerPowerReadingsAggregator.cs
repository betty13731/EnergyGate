using EnergyGate.Core.BusinessLogic.Contracts;

namespace EnergyGate.Core.BusinessLogic.Services;

internal static class SteampowerPowerReadingsAggregator
{
    /// <summary>
    /// Для каждого дня суммирует средние почасовые значения мощности (double).
    /// </summary>
    public static Dictionary<int, Dictionary<DateTime, double>> AggregateHourlyAverageSum(
        IEnumerable<PowerReadingDto> readings) =>
        readings.GroupBy(item => item.AccPointId)
            .ToDictionary(
                device => device.Key,
                device => device.GroupBy(item => item.Date.Date)
                    .ToDictionary(
                        day => day.Key,
                        day => day.GroupBy(item => item.Date.Hour).Sum(hour => hour.Average(item => item.Ap))));
}
