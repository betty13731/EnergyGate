using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Services;

public class SteampowerDailyMeasurementService(
    ISteampowerWorkspaceDataService workspaceDataService,
    IPointDataService pointDataService,
    ISteampowerCalculationCache calculationCache) : ISteampowerDailyMeasurementService
{
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromMinutes(1);

    public async Task<IReadOnlyList<DailyMeasurementDto>> LoadDailyMeasurementsAsync(
        ReportPeriod period,
        CancellationToken cancellationToken = default,
        bool forceReload = false)
    {
        var cacheKey = SteampowerCacheKeys.DailyMeasurements(period);
        if (!forceReload && await calculationCache.TryGetAsync<List<DailyMeasurementDto>>(cacheKey, CacheLifetime, cancellationToken) is { } cached)
            return cached;

        try
        {
            var (monthStart, lastDay, endExclusive) = SteampowerPeriodHelper.GetBounds(period);
            var sourcePoints = await workspaceDataService.LoadDevicePointsAsync(cancellationToken);
            var devices = GetMeasurementDevices(sourcePoints);
            var powerDeviceIds = devices.Where(device => device.Data == DataType.Power)
                .Select(device => device.Id).ToArray();
            var deviceIds = devices.Select(device => device.Id).ToArray();
            var powerRows = await pointDataService.GetPowerReadingsAsync(
                powerDeviceIds, monthStart, endExclusive, cancellationToken);
            IReadOnlyList<EnergyReadingDto> energyRows = [];
            if (deviceIds.Length > 0)
            {
                var monthlyRows = await pointDataService.GetEnergyReadingsAsync(
                    deviceIds, monthStart, endExclusive, cancellationToken);
                var previousRows = await pointDataService.GetLatestEnergyReadingsBeforeAsync(
                    deviceIds, monthStart, cancellationToken);
                energyRows = previousRows.Concat(monthlyRows).ToList();
            }

            return await CreateAndCacheDailyMeasurementsAsync(
                period, devices, powerRows, energyRows, cancellationToken);
        }
        catch (Exception exception) when (SteampowerDatabaseExceptionHelper.IsDatabaseException(exception))
        {
            throw new InvalidOperationException(
                "Не удалось загрузить дневные измерения Steampower из базы данных.", exception);
        }
    }

    public async Task<IReadOnlyList<DailyMeasurementDto>> LoadDailyMeasurementsFromSnapshotAsync(
        SteampowerCalculationRunSnapshot snapshot,
        CancellationToken cancellationToken = default)
    {
        if (!snapshot.MeasurementsLoaded)
            throw new InvalidOperationException("Входные показания расчётного запуска не загружены.");

        var devices = GetMeasurementDevices(snapshot.DevicePoints);
        var powerDeviceIds = devices.Where(device => device.Data == DataType.Power)
            .Select(device => device.Id).ToHashSet();
        var deviceIds = devices.Select(device => device.Id).ToHashSet();
        var powerRows = snapshot.Readings.PowerReadings
            .Where(reading => powerDeviceIds.Contains(reading.AccPointId)).ToList();
        var energyRows = snapshot.Readings.PreviousEnergyReadings
            .Concat(snapshot.Readings.MonthlyEnergyReadings)
            .Where(reading => deviceIds.Contains(reading.AccPointId))
            .ToList();
        return await CreateAndCacheDailyMeasurementsAsync(
            snapshot.Period, devices, powerRows, energyRows, cancellationToken);
    }

    private List<MeasurementDevice> GetMeasurementDevices(IEnumerable<SteampowerDevicePoint> sourcePoints) =>
        sourcePoints
            .Where(device => device.Point.Data == DataType.Power || device.Point.Data == DataType.Energy)
            .Select(device => new MeasurementDevice(
                device.Point.Id,
                device.Point.Name ?? string.Empty,
                device.Point.Addr,
                device.Point.Data,
                device.Point.Cnst,
                device.Point.Klf,
                device.Point.K,
                workspaceDataService.GetComPort(device)))
            .ToList();

    private async Task<IReadOnlyList<DailyMeasurementDto>> CreateAndCacheDailyMeasurementsAsync(
        ReportPeriod period,
        IReadOnlyList<MeasurementDevice> devices,
        IReadOnlyList<PowerReadingDto> powerRows,
        IReadOnlyList<EnergyReadingDto> energyRows,
        CancellationToken cancellationToken)
    {
        var (monthStart, lastDay, _) = SteampowerPeriodHelper.GetBounds(period);
        var powerByDevice = SteampowerPowerReadingsAggregator.AggregateHourlyAverageSum(powerRows);
        var energyByDevice = energyRows.GroupBy(item => item.AccPointId)
            .ToDictionary(group => group.Key, group => group.OrderBy(item => item.Date).ToList());
        var result = new List<DailyMeasurementDto>();

        foreach (var device in devices)
        {
            powerByDevice.TryGetValue(device.Id, out var powerByDay);
            energyByDevice.TryGetValue(device.Id, out var energy);
            powerByDay ??= new Dictionary<DateTime, double>();
            energy ??= [];

            var energyIndex = 0;
            EnergyReadingDto? previous = null;
            while (energyIndex < energy.Count && energy[energyIndex].Date < monthStart)
                previous = energy[energyIndex++];

            for (var day = monthStart; day <= lastDay; day = day.AddDays(1))
            {
                var nextDay = day.AddDays(1);
                var startReading = previous;
                var endReading = previous;
                while (energyIndex < energy.Count && energy[energyIndex].Date < nextDay)
                    endReading = energy[energyIndex++];
                previous = endReading;
                var hasValue = device.Data == DataType.Power
                    ? powerByDay.ContainsKey(day.Date)
                        || device.Constant != 0
                        || startReading?.Ap is not null && endReading?.Ap is not null
                    : startReading?.Ap is not null && endReading?.Ap is not null;
                if (!hasValue) continue;

                result.Add(new DailyMeasurementDto
                {
                    DeviceId = device.Id,
                    Address = device.Address.ToString(),
                    Name = device.Name,
                    Data = device.Data,
                    Date = day.Date,
                    StartValue = startReading?.Ap,
                    EndValue = endReading?.Ap,
                    PowerValue = device.Data == DataType.Power && powerByDay.TryGetValue(day.Date, out var powerValue) ? powerValue : null,
                    ConstantValue = device.Data == DataType.Power && device.Constant != 0
                        ? device.Constant * 24
                        : null,
                    Coefficient = (double?)device.Coefficient,
                    Klf = (double?)device.Klf,
                    ComPort = device.ComPort
                });
            }
        }

        var ordered = result.OrderBy(item => item.Date).ThenBy(item => item.DeviceId).ToList();
        ApplyPeriodTotals(ordered);
        await calculationCache.StoreAsync(SteampowerCacheKeys.DailyMeasurements(period), ordered, cancellationToken);
        return ordered;
    }

    private static void ApplyPeriodTotals(IReadOnlyList<DailyMeasurementDto> rows)
    {
        foreach (var group in rows.GroupBy(row => row.DeviceId))
        {
            var first = group.First();
            double? total;
            if (first.Data == DataType.Power)
            {
                total = group.Where(row => row.AccountingValue.HasValue)
                    .Sum(row => row.AccountingValue.GetValueOrDefault());
            }
            else
            {
                var readings = group.Where(row => row.StartValue.HasValue && row.EndValue.HasValue)
                    .OrderBy(row => row.Date)
                    .ToList();
                total = readings.Count == 0
                    ? null
                    : readings[^1].EndValue - readings[0].StartValue;
            }

            foreach (var row in group) row.PeriodTotal = total;
        }
    }

    private sealed record MeasurementDevice(int Id, string Name, int Address, DataType Data, float Constant, float Klf, float? Coefficient, string ComPort);
}
