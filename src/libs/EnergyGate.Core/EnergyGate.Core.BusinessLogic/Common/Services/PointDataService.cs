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

    public PointDataService(IDbContextFactory<PointDataContext> dbContextFactory, ILogger<PointDataService> logger)
    {
        _dbContextFactory = dbContextFactory;
        _logger = logger;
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

    public async Task<IReadOnlyList<EnergyReadingDto>> GetLatestEnergyReadingsInRangeAsync(
        IReadOnlyCollection<int> accPointIds,
        DateTime fromInclusive,
        DateTime toInclusive,
        CancellationToken cancellationToken = default)
    {
        if (accPointIds.Count == 0)
            return [];

        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await LoadLatestEnergyReadingsInRangeAsync(
            dbContext, accPointIds, fromInclusive, toInclusive, cancellationToken);
    }

    public async Task<SteampowerCalculationRunReadings> LoadCalculationRunReadingsAsync(
        IReadOnlyCollection<int> powerPointIds,
        IReadOnlyCollection<int> energyPointIds,
        IReadOnlyCollection<int> dailyPointIds,
        ReportPeriod period,
        CancellationToken cancellationToken = default)
    {
        var (monthStart, lastDay, endExclusive) = SteampowerPeriodHelper.GetBounds(period);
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
            return new SteampowerCalculationRunReadings(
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

                    switch (commandType)
                    {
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
