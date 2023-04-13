using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.Core.Domen;
using EnergyGate.Core.DataAccess.Context;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using System.Data;

namespace EnergyGate.Core.BusinessLogic.Services;
public class PointDataService : IPointDataService
{
    protected readonly IDbContextFactory<PointDataContext> _dbContextFactory;
    public PointDataService(IDbContextFactory<PointDataContext> dbContextFactory) =>
        _dbContextFactory = dbContextFactory;

    private Dictionary<DbCommandType, string> _commands = new()
    {
      {DbCommandType.PowerHistorySproc, @"CALL `_power`(@id);"},
      {DbCommandType.InsertVoltage, @"insert into `u1` (Device_id,DateTimeStamp,u1) VALUES (@id,@date,@data1);" },
      {DbCommandType.UpdateInstant, @"update instant set datetimestamp = @date,value = case when tag_id = 10 then @data0 else 
               case when tag_id = 11 then @data1 else case when tag_id = 12 then @data2 
               else case when tag_id = 13 then @data3 else value end  end end end WHERE device_id = @id;" },
      {DbCommandType.InsertEnergy, @"insert into energy (inquiry_datetimestamp,Device_id,DateTimeStamp,Ap,An,Rp,Rn) values(@date,@id,@date,@data0,@data1,@data2,@data3);" },
      {DbCommandType.InsertError, @"insert into errors (datetimestamp, device_id, error_message) values(@date,@id,@message);"},
      {DbCommandType.InsertPower, @"insert into `power` (device_id, datetimestamp, pi, bad, ap, an, rp, rn) values(@id,@date,@pi,@bad,@data0,@data1,@data2,@data3);
                                      update devices set lastpowerdatetime = (select max(datetimestamp) from power where device_id = @id) WHERE device_id = @id;"}
    };
    public string? this[DbCommandType dbCommand] => _commands[dbCommand];
    public async Task<int> ExecuteBatchCommand(IEnumerable<IDbCommandContext> pointDatas, CancellationToken Cancel = default)
    {
        using (var dbContext = await _dbContextFactory.CreateDbContextAsync(Cancel))
        {
            foreach (var commandType in _commands.Keys)
            {
                try
                {
                    var entities = pointDatas.Where(p => p.CommandType.Equals(commandType))?.Select(p => p.Parameters.First())?.ToList();
                    if (entities?.Count is 0) continue;

                    switch (commandType)
                    {
                        case DbCommandType.InsertEnergy:
                            {
                                var data = entities.Select(p => (Energy)p);
                                await dbContext.Energies.AddRangeAsync(data, Cancel);
                                var result = await dbContext.SaveChangesAsync(Cancel);
                            }
                            break;
                        case DbCommandType.InsertError:
                            {
                                await dbContext.Errors.AddRangeAsync(((IEnumerable<Error>)entities), Cancel);
                                var result = await dbContext.SaveChangesAsync(Cancel);
                            }
                            break;
                        case DbCommandType.InsertVoltage:
                            {
                                await dbContext.Voltages.AddRangeAsync((IEnumerable<Voltage>)entities, Cancel);
                                var result = await dbContext.SaveChangesAsync(Cancel);
                            }
                            break;
                        case DbCommandType.InsertPower:
                            {
                                await dbContext.Powers.AddRangeAsync((IEnumerable<Power>)entities, Cancel);
                                var result = await dbContext.SaveChangesAsync(Cancel);
                            }
                            break;
                        default:
                            {
                                if (dbContext?.Database.GetDbConnection().State == ConnectionState.Closed)
                                {
                                    await dbContext.Database.OpenConnectionAsync(Cancel);
                                }
                                var batch = dbContext?.Database.GetDbConnection().CreateBatch();
                                pointDatas.Where(p => p.CommandType.Equals(commandType))?.ToList().ForEach(value =>
                                {
                                    var batchCommand = new MySqlBatchCommand(this[value.CommandType]);
                                    batchCommand.Parameters.AddRange(value.Parameters);
                                    batch?.BatchCommands.Add(batchCommand);
                                });

                                var result = await batch.ExecuteNonQueryAsync(Cancel);
                            }
                            break;
                    }
                    // var bulkConfig = new BulkConfig() { SetOutputIdentity = true };                

                    //   await dbContext.BulkInsertAsync(entities, new BulkConfig { SetOutputIdentity = false }, (a) => Console.Write(a));
                    //if (dbContext?.Database.GetDbConnection().State == ConnectionState.Closed)
                    //{
                    //    await dbContext.Database.OpenConnectionAsync(Cancel);
                    //}
                }
                catch (Exception ex) { }
            }
        }
        return 0;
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
            catch (Exception ex) { return new List<(int id, DateTime date)>(); }
        }
    }
}
