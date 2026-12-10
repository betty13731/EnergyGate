using EnergyGate.Core.BusinessLogic.Contracts;

namespace EnergyGate.Core.BusinessLogic.Services;

internal static class SteampowerPowerReadingsAggregator
{
    public static Dictionary<int, Dictionary<DateTime, TValue>> AggregateByDeviceAndDay<TValue>(
        IEnumerable<PowerReadingDto> readings,
        Func<IEnumerable<PowerReadingDto>, TValue> aggregateDay) =>
        readings.GroupBy(item => item.AccPointId)
            .ToDictionary(
                device => device.Key,
                device => device.GroupBy(item => item.Date.Date)
                    .ToDictionary(day => day.Key, day => aggregateDay(day)));

    /// <summary>
    /// Для каждого дня суммирует средние почасовые значения мощности (double).
    /// </summary>
    public static Dictionary<int, Dictionary<DateTime, double>> AggregateHourlyAverageSum(
        IEnumerable<PowerReadingDto> readings) =>
        AggregateByDeviceAndDay(
            readings,
            day => day.GroupBy(item => item.Date.Hour).Sum(hour => hour.Average(item => item.Ap)));

    /// <summary>
    /// Для каждого дня суммирует средние почасовые значения мощности (decimal, для точного накопления).
    /// </summary>
    public static Dictionary<int, Dictionary<DateTime, decimal>> AggregateHourlyAverageSumAsDecimal(
        IEnumerable<PowerReadingDto> readings) =>
        AggregateByDeviceAndDay(
            readings,
            day => day.GroupBy(item => item.Date.Hour).Sum(hour => hour.Average(item => (decimal)item.Ap)));
}