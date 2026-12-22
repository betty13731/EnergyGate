using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.Domen.Entities;
using EnergyGate.Core.DataAccess.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MySqlConnector;
using System.Data;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Services;
/// <summary>Группирует команды по типу и записывает показания пакетно.</summary>
public class PointDataService : IPointDataService
{
    protected readonly IDbContextFactory<PointDataContext> _dbContextFactory;
    private readonly ILogger<PointDataService> _logger;
    private readonly SqliteMeterDataCache meterCache;

    public PointDataService(IDbContextFactory<PointDataContext> dbContextFactory, ILogger<PointDataService> logger)
    {
        _dbContextFactory = dbContextFactory;
        _logger = logger;
        meterCache = new(logger);
    }

    private Dictionary<DbCommandType, string> _commands = new()
    {
      {DbCommandType.PowerHistorySproc, @"CALL `_power`(@id);"},
      {DbCommandType.InsertVoltage, @"insert into `u1` (Device_id,DateTimeStamp,u1) VALUES (@id,@date,@data1);" },
      {DbCommandType.UpdateInstant, @"update instant set datetimestamp = @date,value = case when tag_id = 10 then @data0 else 
               case when tag_id = 11 then @data1 else case when tag_id = 12 then @data2 
               else case when tag_id = 13 then @data3 else value end  end end end WHERE device_id = @id;" },
      {DbCommandType.InsertEnergy, @"insert into energy (inquiry_datetimestamp,Device_id,DateTimeStamp,Ap,An,Rp,Rn) values(@date,@id,@date,@data0,@data1,@data2,@data3);" },
      {DbCommandType.UpdateEnergy, @"CALL `SaveEnergyInput`(@id,@date,@data0);" },
      {DbCommandType.InsertError, @"insert into errors (datetimestamp, device_id, error_message) values(@date,@id,@message);"},
      {DbCommandType.InsertPower, @"insert into `power` (device_id, datetimestamp, pi, bad, ap, an, rp, rn) values(@id,@date,@pi,@bad,@data0,@data1,@data2,@data3);
                                      update devices set lastpowerdatetime = (select max(datetimestamp) from power where device_id = @id) WHERE device_id = @id;"},
      {DbCommandType.UpdatePower, @"CALL `SavePowerInput`(@id,@date,@data0);"},
        {DbCommandType.InsertInquiry,@"insert into inquirys(inquiry_datetimestamp) values(@date);" }
    };
    public string? this[DbCommandType dbCommand] => _commands[dbCommand];

    public async Task<IReadOnlyList<PowerReadingDto>> GetPowerReadingsAsync(
        IReadOnlyCollection<int> accPointIds,
        DateTime fromInclusive,
        DateTime toExclusive,
        CancellationToken cancellationToken = default)
    {
        if (accPointIds.Count == 0)
            return [];

        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await dbContext.Powers.AsNoTracking()
            .Where(item => accPointIds.Contains(item.AccPointId)
                && item.Date >= fromInclusive
                && item.Date < toExclusive)
            .Select(item => new PowerReadingDto(item.AccPointId, item.Date, item.Ap))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<EnergyReadingDto>> GetEnergyReadingsAsync(
        IReadOnlyCollection<int> accPointIds,
        DateTime fromInclusive,
        DateTime toExclusive,
        CancellationToken cancellationToken = default)
    {
        if (accPointIds.Count == 0)
            return [];

        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await dbContext.Energies.AsNoTracking()
            .Where(item => accPointIds.Contains(item.AccPointId)
                && item.Date >= fromInclusive
                && item.Date < toExclusive)
            .Select(item => new EnergyReadingDto(item.AccPointId, item.Date, item.Ap))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<EnergyReadingDto>> GetLatestEnergyReadingsBeforeAsync(
        IReadOnlyCollection<int> accPointIds,
        DateTime beforeExclusive,
        CancellationToken cancellationToken = default)
    {
        if (accPointIds.Count == 0)
            return [];

        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await LoadLatestEnergyReadingsBeforeAsync(dbContext, accPointIds, beforeExclusive, cancellationToken);
    }

    public async Task<CalculationReadings> LoadCalculationRunReadingsAsync(
        IReadOnlyCollection<int> powerPointIds,
        IReadOnlyCollection<int> energyPointIds,
        IReadOnlyCollection<int> dailyPointIds,
        ReportPeriod period,
        CancellationToken cancellationToken = default, bool refresh = false)
    {
        // Для ручного ввода нужны исходные записи с точным временем и без округления.
        if (!refresh && dailyPointIds.Count == 0)
            return await LoadRawAsync(powerPointIds, energyPointIds, dailyPointIds, period, cancellationToken);

        var (month, last, end) = PeriodHelper.GetBounds(period);
        var ids = dailyPointIds.Concat(powerPointIds).Concat(energyPointIds).Distinct().ToArray();
        await using var context = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var data = await LoadMonthAsync(Source(context), month, ids, cancellationToken, refresh);
        var power = powerPointIds.ToHashSet();
        var energy = energyPointIds.ToHashSet();
        var daily = dailyPointIds.ToHashSet();
        EnergyReadingDto[] Latest(DateTime from, DateTime through, HashSet<int> selected) =>
            data.Energy.Where(r => selected.Contains(r.AccPointId) && r.Date >= from && r.Date <= through)
                .GroupBy(r => r.AccPointId).Select(g => g.MaxBy(r => r.Date)!).ToArray();
        return new CalculationReadings(
            data.Power.Where(r => power.Contains(r.AccPointId) && r.Date < end).ToArray(),
            data.Energy.Where(r => daily.Contains(r.AccPointId) && r.Date >= month && r.Date < end).ToArray(),
            data.Energy.Where(r => daily.Contains(r.AccPointId) && r.Date < month).ToArray(),
            Latest(month.AddMinutes(-30), month, energy),
            Latest(month.AddMinutes(-45), month, power),
            Latest(last, end, power.Union(energy).ToHashSet()));
    }

    private Task<(PowerReadingDto[] Power, EnergyReadingDto[] Energy)> LoadMonthAsync(
        string source, DateTime month, int[] ids, CancellationToken cancellationToken, bool refresh) =>
        meterCache.LoadAsync(source, month, ids, async missing =>
        {
            var next = month.AddMonths(1);
            var fullMonth = new ReportPeriod(next.AddDays(-1), ArchivePeriod.Monthly);
            var raw = await LoadRawAsync(missing, [], missing, fullMonth, cancellationToken);
            var hours = raw.PowerReadings.GroupBy(r => (r.AccPointId, Hour: r.Date.Date.AddHours(r.Date.Hour)))
                .Select(g => new PowerReadingDto(g.Key.AccPointId, g.Key.Hour, g.Average(r => r.Ap))).ToArray();
            // Начало суток берём из последнего предыдущего показания. Полночь сохраняем
            // отдельно, поскольку расчёт включает правую границу, а расшифровка исключает.
            var days = raw.MonthlyEnergyReadings.GroupBy(r => (r.AccPointId, r.Date.Date))
                .Select(g => g.MaxBy(r => r.Date)!)
                .Concat(raw.MonthlyEnergyReadings.Where(r => r.Date.TimeOfDay == TimeSpan.Zero))
                .Concat(raw.EndBoundaryReadings.Where(r => r.Date == next))
                .Concat(raw.PreviousEnergyReadings).Distinct().ToArray();
            return (hours, days);
        }, cancellationToken, refresh);

    private static string Source(PointDataContext context)
    {
        var settings = new MySqlConnectionStringBuilder(context.Database.GetDbConnection().ConnectionString);
        return $"{settings.Server}:{settings.Port}/{settings.Database}";
    }

    private async Task<CalculationReadings> LoadRawAsync(
        IReadOnlyCollection<int> powerPointIds, IReadOnlyCollection<int> energyPointIds,
        IReadOnlyCollection<int> dailyPointIds, ReportPeriod period, CancellationToken cancellationToken)
    {
        var (monthStart, lastDay, endExclusive) = PeriodHelper.GetBounds(period);
        var allPointIds = powerPointIds.Concat(energyPointIds).Distinct().ToArray();

        await using var strategyContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var strategy = strategyContext.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
            await using var transaction = await dbContext.Database.BeginTransactionAsync(
                IsolationLevel.RepeatableRead, cancellationToken);

            IReadOnlyList<PowerReadingDto> powerReadings = powerPointIds.Count == 0
                ? []
                : await dbContext.Powers.AsNoTracking()
                    .Where(item => powerPointIds.Contains(item.AccPointId)
                        && item.Date >= monthStart
                        && item.Date < endExclusive)
                    .Select(item => new PowerReadingDto(item.AccPointId, item.Date, item.Ap))
                    .ToListAsync(cancellationToken);
            IReadOnlyList<EnergyReadingDto> monthlyEnergyReadings = dailyPointIds.Count == 0
                ? []
                : await dbContext.Energies.AsNoTracking()
                    .Where(item => dailyPointIds.Contains(item.AccPointId)
                        && item.Date >= monthStart
                        && item.Date < endExclusive)
                    .Select(item => new EnergyReadingDto(item.AccPointId, item.Date, item.Ap))
                    .ToListAsync(cancellationToken);
            IReadOnlyList<EnergyReadingDto> previousEnergyReadings = dailyPointIds.Count == 0
                ? []
                : await LoadLatestEnergyReadingsBeforeAsync(dbContext, dailyPointIds, monthStart, cancellationToken);
            IReadOnlyList<EnergyReadingDto> energyStartBoundaryReadings = energyPointIds.Count == 0
                ? []
                : await LoadLatestEnergyReadingsInRangeAsync(
                    dbContext, energyPointIds, monthStart.AddMinutes(-30), monthStart, cancellationToken);
            IReadOnlyList<EnergyReadingDto> powerStartBoundaryReadings = powerPointIds.Count == 0
                ? []
                : await LoadLatestEnergyReadingsInRangeAsync(
                    dbContext, powerPointIds, monthStart.AddMinutes(-45), monthStart, cancellationToken);
            IReadOnlyList<EnergyReadingDto> endBoundaryReadings = allPointIds.Length == 0
                ? []
                : await LoadLatestEnergyReadingsInRangeAsync(
                    dbContext, allPointIds, lastDay, endExclusive, cancellationToken);

            await transaction.CommitAsync(cancellationToken);
            return new CalculationReadings(
                powerReadings,
                monthlyEnergyReadings,
                previousEnergyReadings,
                energyStartBoundaryReadings,
                powerStartBoundaryReadings,
                endBoundaryReadings);
        });
    }

    private static async Task<IReadOnlyList<EnergyReadingDto>> LoadLatestEnergyReadingsBeforeAsync(
        PointDataContext dbContext,
        IReadOnlyCollection<int> accPointIds,
        DateTime beforeExclusive,
        CancellationToken cancellationToken)
    {
        var latestDates = dbContext.Energies.AsNoTracking()
            .Where(item => accPointIds.Contains(item.AccPointId) && item.Date < beforeExclusive)
            .GroupBy(item => item.AccPointId)
            .Select(group => new { AccPointId = group.Key, Date = group.Max(item => item.Date) });

        return await (
            from energy in dbContext.Energies.AsNoTracking()
            join latest in latestDates
                on new { energy.AccPointId, energy.Date } equals new { latest.AccPointId, latest.Date }
            select new EnergyReadingDto(energy.AccPointId, energy.Date, energy.Ap))
            .ToListAsync(cancellationToken);
    }

    private static async Task<IReadOnlyList<EnergyReadingDto>> LoadLatestEnergyReadingsInRangeAsync(
        PointDataContext dbContext,
        IReadOnlyCollection<int> accPointIds,
        DateTime fromInclusive,
        DateTime toInclusive,
        CancellationToken cancellationToken)
    {
        var latestDates = dbContext.Energies.AsNoTracking()
            .Where(item => accPointIds.Contains(item.AccPointId)
                && item.Date >= fromInclusive
                && item.Date <= toInclusive)
            .GroupBy(item => item.AccPointId)
            .Select(group => new { AccPointId = group.Key, Date = group.Max(item => item.Date) });

        return await (
            from energy in dbContext.Energies.AsNoTracking()
            join latest in latestDates
                on new { energy.AccPointId, energy.Date } equals new { latest.AccPointId, latest.Date }
            select new EnergyReadingDto(energy.AccPointId, energy.Date, energy.Ap))
            .ToListAsync(cancellationToken);
    }

    public async Task<int> ExecuteBatchCommand(IEnumerable<IDbCommandContext> pointDatas, CancellationToken Cancel = default)
    {
        try
        {
            return await ExecuteBatchCommandCore(pointDatas, Cancel);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Не удалось выполнить пакет команд.");
            throw;
        }
    }

    private async Task<int> SaveManualAsync(MySqlConnection connection, IDbCommandContext input,
        CancellationToken cancellationToken)
    {
        using var save = new MySqlCommand(this[input.CommandType], connection);
        save.Parameters.AddRange(input.Parameters!);
        var id = Convert.ToInt32(save.Parameters["@id"].Value);
        var date = (DateTime)save.Parameters["@date"].Value!;
        // GET_LOCK принадлежит соединению. Проверка и вставка внутри CALL выполняются под одним ключом.
        var key = FormattableString.Invariant($"EnergyGate:{connection.Database}:{input.CommandType}:{id}:{date:yyyyMMddHHmmss}");
        using var guard = new MySqlCommand("SELECT GET_LOCK(SHA2(@key, 256), 10)", connection);
        guard.Parameters.AddWithValue("@key", key);
        try
        {
            var acquired = await guard.ExecuteScalarAsync(cancellationToken);
            if (acquired is null or DBNull || Convert.ToInt32(acquired) != 1)
                throw new TimeoutException($"Не получена блокировка записи показания прибора {id} за {date:dd.MM.yyyy HH:mm:ss}.");
            return await save.ExecuteNonQueryAsync(cancellationToken);
        }
        finally
        {
            if (connection.State == ConnectionState.Open)
            {
                guard.CommandText = "SELECT RELEASE_LOCK(SHA2(@key, 256))";
                await guard.ExecuteScalarAsync(CancellationToken.None);
            }
        }
    }

    private async Task<int> ExecuteBatchCommandCore(
        IEnumerable<IDbCommandContext> pointDatas,
        CancellationToken cancellationToken)
    {
        var commands = pointDatas.ToArray();
        if (commands.Length == 0) return 0;

        var result = 0;
        await using (var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken))
        {
            foreach (var commandType in _commands.Keys)
            {
                    var matchingCommands = commands.Where(p => p.CommandType.Equals(commandType)).ToArray();
                    if (matchingCommands.Length == 0) continue;
                    var entities = matchingCommands.Select(p => p.Parameters!.First()).ToList();

                    var changed = commandType switch
                    {
                        DbCommandType.InsertEnergy => entities.Cast<Energy>().Select(r => r.AccPointId),
                        DbCommandType.InsertPower => entities.Cast<Power>().Select(r => r.AccPointId),
                        DbCommandType.UpdateEnergy or DbCommandType.UpdatePower or DbCommandType.PowerHistorySproc =>
                            matchingCommands.Select(c => Convert.ToInt32(c.Parameters!.OfType<System.Data.Common.DbParameter>()
                                .First(p => p.ParameterName.TrimStart('@') == "id").Value)),
                        _ => Enumerable.Empty<int>()
                    };
                    var changedIds = changed.Distinct().ToArray();
                    IEnumerable<DateTime> dates = commandType switch
                    {
                        DbCommandType.InsertEnergy => entities.Cast<Energy>().Select(r => r.Date),
                        DbCommandType.InsertPower => entities.Cast<Power>().Select(r => r.Date),
                        DbCommandType.UpdateEnergy or DbCommandType.UpdatePower =>
                            matchingCommands.Select(c => (DateTime)c.Parameters!.OfType<System.Data.Common.DbParameter>()
                                .First(p => p.ParameterName.TrimStart('@') == "date").Value!),
                        _ => []
                    };
                    var months = dates.Select(d => new DateTime(d.Year, d.Month, 1)).ToHashSet();
                    switch (commandType)
                    {
                        case DbCommandType.UpdateEnergy:
                        case DbCommandType.UpdatePower:
                            {
                                var connection = (MySqlConnection)dbContext.Database.GetDbConnection();
                                if (connection.State == ConnectionState.Closed)
                                    await dbContext.Database.OpenConnectionAsync(cancellationToken);
                                foreach (var command in matchingCommands)
                                    result += await SaveManualAsync(connection, command, cancellationToken);
                            }
                            break;
                        case DbCommandType.InsertEnergy:
                            {
                                var data = entities.Select(p => (Energy)p);
                                await dbContext.Energies.AddRangeAsync(data, cancellationToken);
                                result += await dbContext.SaveChangesAsync(cancellationToken);
                            }
                            break;
                        case DbCommandType.InsertInquiry:
                            {
                                var data = entities.Select(p => (Inquiry)p);
                                await dbContext.Inquirys.AddRangeAsync(data, cancellationToken);
                                result += await dbContext.SaveChangesAsync(cancellationToken);
                            }
                            break;
                        case DbCommandType.InsertError:
                            {
                                var data = entities.Select(p => (Error)p);
                                await dbContext.Errors.AddRangeAsync(data, cancellationToken);
                                result += await dbContext.SaveChangesAsync(cancellationToken);
                            }
                            break;
                        case DbCommandType.InsertVoltage:
                            {
                                var data = entities.Select(p => (Voltage)p);
                                await dbContext.Voltages.AddRangeAsync(data, cancellationToken);
                                result += await dbContext.SaveChangesAsync(cancellationToken);
                            }
                            break;
                        case DbCommandType.InsertPower:
                            {
                                var data = entities.Select(p => (Power)p);
                                await dbContext.Powers.AddRangeAsync(data, cancellationToken);
                                result += await dbContext.SaveChangesAsync(cancellationToken);
                            }
                            break;
                        default:
                            {
                                if (dbContext.Database.GetDbConnection().State == ConnectionState.Closed)
                                {
                                    await dbContext.Database.OpenConnectionAsync(cancellationToken);
                                }
                                using var batch = dbContext.Database.GetDbConnection().CreateBatch();
                                foreach (var value in matchingCommands)
                                {
                                    var batchCommand = new MySqlBatchCommand(this[value.CommandType]);
                                    batchCommand.Parameters.AddRange(value.Parameters!);
                                    batch.BatchCommands.Add(batchCommand);
                                }

                                result += await batch.ExecuteNonQueryAsync(cancellationToken);
                            }
                            break;
                    }
                    if (changedIds.Length != 0)
                    {
                        var source = Source(dbContext);
                        await meterCache.InvalidateAsync(source, changedIds, months,
                            commandType is DbCommandType.InsertEnergy or DbCommandType.UpdateEnergy);
                        foreach (var month in months)
                        {
                            try
                            {
                                await LoadMonthAsync(source, month, changedIds, CancellationToken.None, refresh: true);
                            }
                            catch (Exception ex)
                            {
                                _logger.LogWarning(ex, "Показания записаны, не удалось обновить кэш за {Month:yyyy-MM}", month);
                            }
                        }
                    }
            }

        }
        return result;
    }
    public async Task<IEnumerable<(int id, DateTime date)>> GetLastPowerDates(CancellationToken Cancel = default)
    {
        using (var dbContext = await _dbContextFactory.CreateDbContextAsync(Cancel))
        {
            try
            {
                var result = await dbContext.Powers.GroupBy(g => g.AccPointId).Select(p => ValueTuple.Create(p.Key, p.Max(x => x.Date))).ToListAsync();
                return result.ToList();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Не удалось получить даты последних показаний мощности.");
                return new List<(int id, DateTime date)>();
            }
        }
    }
}
