using EnergyGate.DeviceFactory.Abstractions;
using EnergyGate.EntityFramework;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using EnergyGate.Domen;
using System.Globalization;

namespace EnergyGate.DeviceFactory.Implementation;

public class Mercury201Device : AccPointDevice
{
    private DateTime? lastDbExec;
    public Mercury201Device(AccPoint accPoint, ModelCommands commands, IVirtualPortConnect serialConnect, IDbContextFactory<PointDataContext> contextFactory, ILogger<IBaseDevice> logger) : 
        base(accPoint, commands, contextFactory, serialConnect, logger) { }
    public override Task<bool> GetLiveDataAsync(CancellationToken Cancel = default)
    {
        if (_accPoint.Stop_dev) {
            Status = !_accPoint.Stop_dev;
            Task<bool>.FromResult(Status);
        }
        _virtualPortConnect.Options.SleepRead = 2000;
        Status = TryExecute(PCommandType.CountsEnergy, CountsEnergy);
        return Task<bool>.FromResult(Status);
    }
    public override Task<bool> GetHistoryDataAsync(CancellationToken Cancel = default)
    {
        return Task<bool>.FromResult(Status);
    }
    public async void DoPowerStored() 
    {
        using (var context = await _dbContextFactory.CreateDbContextAsync()) {
            var parameter = CreateDbParameter("@id", _accPoint.Id);
            var response = await context.Database.ExecuteSqlRawAsync(PowerHistorySproc, parameter);
        }
    }
    public async void CountsEnergy(byte[]? buffer)
    {
        var data = (_commands as Mercury201Commands)?.ConvertBytesToEnergyCounts(buffer);
        _logger?.LogInformation($"{_accPoint} {nameof(PCommandType.CountsEnergy)}:{data[0]}");

        var date = GetDate();
        if (date is null) return;
        
        if (data[0].Equals(0))
        {
            using (var context = await _dbContextFactory.CreateDbContextAsync()) {
                var parameters = new object[] {
                    CreateDbParameter("@date",date),
                    CreateDbParameter("@message",$"'{nameof(Mercury201Device)} addr {_accPoint.Addr} Нет ответа счетчика"),
                    CreateDbParameter("@id", _accPoint.Id)
                };
                var response = await context.Database.ExecuteSqlRawAsync(InsertErrors, parameters);
            }
            return;
        }
            
        using (var context = await _dbContextFactory.CreateDbContextAsync()) 
        {
            var parameters = new object[] {
                CreateDbParameter("@date",date),
                CreateDbParameter("@data0",data[0]),
                CreateDbParameter("@data1",data[1]),
                CreateDbParameter("@data2",data[2]),
                CreateDbParameter("@data3",data[3]),
                CreateDbParameter("@id", _accPoint.Id)
            };
            var response = await context.Database.ExecuteSqlRawAsync(InsertEnergy, parameters);
        }  
        DoPowerStored();
    }
    public DateTime? GetDate()
    {
        var result = DateTime.Now;
        if (result.Minute >= 53 && result.Minute <= 59)
        {
            if (lastDbExec is null || !lastDbExec.Value.Hour.Equals(result.Hour))
            {
                lastDbExec = result;
                return new DateTime(result.Year, result.Month, result.Day, result.Hour, 56, 0);
            }
        }
        return null;
    }
}

public class Mercury201Commands:ModelCommands
{
    public Mercury201Commands() 
    {
        _commands.Add(PCommandType.CountsEnergy,
                           new PCommandContext(PCommandType.CountsEnergy, new byte[] {0x27}, 23));
    }   
    public Single[] ConvertBytesToEnergyCounts(byte[]? buffer)
    {       
        if (buffer is null)
        {
            throw new NullReferenceException();
        }
        var result = new Single[4];
        byte[] sum1 = buffer.Skip(5).Take(4).ToArray();
        byte[] sum2 = buffer.Skip(9).Take(4).ToArray();

        float s1 = Convert.ToSingle(BitConverter.ToString(sum1, 0).Replace("-", "").Insert(6, CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator));
        float s2 = Convert.ToSingle(BitConverter.ToString(sum2, 0).Replace("-", "").Insert(6, CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator));
        result[0] = s1 + s2;
        return result;
    }   
}

