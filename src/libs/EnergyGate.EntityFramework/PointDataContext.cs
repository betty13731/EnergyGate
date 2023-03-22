using Microsoft.EntityFrameworkCore;
using EnergyGate.Domen;
using Microsoft.Extensions.Logging;
using EnergyGate.EntityFramework.Abstractions;
using MySqlConnector;
using System.Data;
using System.Data.Common;

namespace EnergyGate.EntityFramework;

/// <summary>
///  Служебный класс для работы с контекстом и соединением к БД
/// </summary>
public class PointDbCommandContext {
    private object[]? _parameters;
    public object[]? Parameters => _parameters;

    private readonly PointDbCommand _type;
    public PointDbCommand Type => _type;
    public PointDbCommandContext(PointDbCommand type, (string name, object value)[] values) {
       _parameters = CreateDbParameters(values);
        _type = type;
    }
    public object[] CreateDbParameters((string name, object value)[] values)
     {
        return values.Select(pair =>  (DbParameter) new MySqlParameter {
                ParameterName = pair.name,
                Value = pair.value
            }).ToArray();
    }
    private DbParameter CreateDbParameter(string name, object value)
           => new MySqlParameter {
               ParameterName = name,
               Value = value
           };

}
public enum PointDbCommand 
{
    None = 0,
    PowerHistorySproc,
    InsertU1,
    UpdateInstant,          
    InsertEnergy,
    InsertErrors,
    InsertPower,
}
public class PointDataContext : DbContext, IPointDataContext
{
    public int AccPointId { get; set; }
    public DbSet<Error> Errors { get; set; }   
    protected readonly ILogger<IPointDataContext>? _logger;
    public IPointDbHelper DbHelper { get; set; }
   
    public PointDataContext(DbContextOptions<PointDataContext> options ) : base(options) {}    
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder
        .Entity<Error>()
        .HasQueryFilter(f => f.AccPointId.Equals(AccPointId));
    }
}
public class PointDbHelper:IPointDbHelper {
   
    protected readonly IDbContextFactory<PointDataContext> _dbContextFactory;
    public PointDbHelper(IDbContextFactory<PointDataContext> dbContextFactory) 
    {
        _dbContextFactory = dbContextFactory;
    }

    private Dictionary<PointDbCommand, string> _commands = new Dictionary<PointDbCommand, string>()
    {
      {PointDbCommand.PowerHistorySproc, @"CALL `_power`(@id);"},
      {PointDbCommand.InsertU1, @"insert into `u1` (Device_id,DateTimeStamp,u1) VALUES (@id,@date,@data1);" },
      {PointDbCommand.UpdateInstant, @"update instant set datetimestamp = @date,value = case when tag_id = 10 then @data0 else 
               case when tag_id = 11 then @data1 else case when tag_id = 12 then @data2 
               else case when tag_id = 13 then @data3 else value end  end end end WHERE device_id = @id;" },
      {PointDbCommand.InsertEnergy, @"insert into energy (inquiry_datetimestamp,Device_id,DateTimeStamp,Ap,An,Rp,Rn) values(@date,@id,@date,@data0,@data1,@data2,@data3);" },
      {PointDbCommand.InsertErrors, @"insert into errors (datetimestamp, device_id, error_message) values(@date,@id,@message);"},
      {PointDbCommand.InsertPower, @"insert into `power` (device_id, datetimestamp, pi, bad, ap, an, rp, rn) values(@id,@date,@pi,@bad,@data0,@data1,@data2,@data3);
                                      update devices set lastpowerdatetime = (select max(datetimestamp) from power where device_id = @id) WHERE device_id = @id;"}
    };
    public string? this[PointDbCommand dbCommand] => _commands[dbCommand];
    public async Task<bool> ExecuteBatchCommand(IEnumerable<PointDbCommandContext> pointDatas,CancellationToken Cancel = default)
    {
        using (var dbContext = await _dbContextFactory.CreateDbContextAsync())
        {
            try 
            {
                if (dbContext?.Database.GetDbConnection().State == ConnectionState.Closed)
                {
                    await dbContext.Database.OpenConnectionAsync(Cancel);
                }
                var conn = (MySqlConnection?)dbContext?.Database.GetDbConnection();
                //if (conn.State == ConnectionState.Closed) {
                //    await conn.OpenAsync();
                //}

                var batch = new MySqlBatch(conn);
                pointDatas.ToList().ForEach(value => {
                    var batchCommand = new MySqlBatchCommand(this[value.Type]);
                    batchCommand.Parameters.AddRange(value.Parameters);
                    batch.BatchCommands.Add(batchCommand);
                });

                return await batch.ExecuteNonQueryAsync(Cancel) > 0;
            }
            catch (Exception ex) { return false; }
        }
    }   
}
