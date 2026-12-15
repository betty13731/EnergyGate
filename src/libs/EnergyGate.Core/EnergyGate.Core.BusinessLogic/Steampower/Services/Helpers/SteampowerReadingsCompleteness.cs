using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Services;

internal static class SteampowerReadingsCompleteness
{
    public static string? GetWarning(SteampowerCalculationRunSnapshot snapshot)
    {
        if (snapshot.DevicePoints.Count == 0)
            return "Неполные показания. Не загружено ни одной точки учёта.";

        var points = snapshot.DevicePoints.Select(device => device.Point)
            .Where(point => point.Active && point.Auto && point.IsPoll && point.Data is DataType.Power or DataType.Energy)
            .ToList();
        if (points.Count == 0) return null;

        var readings = snapshot.Readings;
        var (start, _, end) = SteampowerPeriodHelper.GetBounds(snapshot.Period);
        var expectedHours = (end - start).Days * 24;
        var hours = readings.PowerReadings
            .Where(row => row.Date >= start && row.Date < end)
            .DistinctBy(row => (row.AccPointId, row.Date.Date, row.Date.Hour))
            .CountBy(row => row.AccPointId).ToDictionary();
        var powerStarts = readings.PowerStartBoundaryReadings.Select(row => row.AccPointId).ToHashSet();
        var energyStarts = readings.EnergyStartBoundaryReadings.Select(row => row.AccPointId).ToHashSet();
        var ends = readings.EndBoundaryReadings.Select(row => row.AccPointId).ToHashSet();

        var missing = new List<string>();
        var power = points.Where(point => point.Data == DataType.Power).ToList();
        var noProfile = power.Count(point => !hours.ContainsKey(point.Id));
        var partial = power.Count(point => hours.TryGetValue(point.Id, out var count) && count < expectedHours);
        var noStart = points.Count(point => !(point.Data == DataType.Power ? powerStarts : energyStarts).Contains(point.Id));
        var noEnd = points.Count(point => !ends.Contains(point.Id));
        if (noProfile > 0) missing.Add($"без профиля: {noProfile}");
        if (partial > 0) missing.Add($"с пропусками по часам: {partial}");
        if (noStart > 0) missing.Add($"без начального показания: {noStart}");
        if (noEnd > 0) missing.Add($"без конечного показания: {noEnd}");
        return missing.Count == 0 ? null
            : $"Неполные показания. Из {points.Count} точек автоматического опроса {string.Join(", ", missing)}. Итоги архива могут быть занижены.";
    }
}
