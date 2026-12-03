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
}