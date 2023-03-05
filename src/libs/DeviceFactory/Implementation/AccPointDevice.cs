using EnergyGate.DeviceFactory.Abstractions;
using EnergyGate.EntityFramework;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using EnergyGate.Domen;
using MySqlConnector;
using System.Data.Common;
using EnergyGate.EntityFramework.Abstractions;

namespace EnergyGate.DeviceFactory.Implementation;
public enum PCommandType
{
    GetStatus,
    SetPassword,
    GetSerialNumber,
    GetInfo,
    DeviceDate,
    VariantIspoln,
    KoeTransform,
    TimeIntegr,
    DisableInit,
    CountsEnergy,
    InstantEnergy,
    CurrentPointer,
    ReadFromMemory
}

public class PCommandContext
{
    private byte[]? _command;
    public byte[]? Command => _command;

    private readonly PCommandType _type;
    private readonly int _bytesRead;
    public int BytesRead => _bytesRead;
  
    public PCommandContext(PCommandType type, byte[] command, int bytesRead)
    {
        _command = command;
        _type = type;
        _bytesRead = bytesRead;
    }
}

public abstract class ModelCommands
{  
    protected Dictionary<PCommandType, PCommandContext?> _commands = new();
   
    public PCommandContext this[PCommandType type] => _commands[type];
}
public class AccPointDevice : BaseDevice, IAccPointDevice { 
    protected readonly IDbContextFactory<PointDataContext> _dbContextFactory;
    protected IVirtualPortConnect _virtualPortConnect;
    public IVirtualPortConnect VirtualPortConnect => _virtualPortConnect;
    protected ModelCommands _commands;
    protected AccPoint _accPoint;
    protected ICrc _crc = new Crc16();
    protected double Ktu { get; set; }
    protected double Kti { get; set; }
    protected double Kt => Ktu * Kti;
    protected int? VarIspoln { get; set; } = 0;
    protected int? ConstAcc { get; set; } = 1000;
    protected string SerialNumber { get; set; }=String.Empty;
    protected bool? IsHistory { get; set; } = false;
    protected  int? MemSize { get; set; } = 0;
    protected int? Tintegr { get;set; } = 60;
    public AccPointDevice(AccPoint accPoint, ModelCommands commands, IDbContextFactory<PointDataContext> contextFactory, IVirtualPortConnect virtualPortConnect, ILogger<IBaseDevice> logger) : base(logger)
    {
        _accPoint = accPoint;        
        _virtualPortConnect = virtualPortConnect;
        _commands = commands;
        _dbContextFactory = contextFactory;
    }
    public virtual bool TryExecute(PCommandType commandType, Action<byte[]>? action, byte[]? addCommand = null)
    {
        byte[]? readBuffer = null;
        var commandContext = _commands[commandType];
        try
        {
            if (addCommand is null) 
            {
                readBuffer = _virtualPortConnect.Read(_crc, _accPoint.AddrArr.Concat(commandContext.Command).ToArray(), commandContext.BytesRead);
            }
            else 
            {
                readBuffer = _virtualPortConnect.Read(_crc, _accPoint.AddrArr.Concat(commandContext.Command).Concat(addCommand).ToArray(), commandContext.BytesRead);
            }
            if (!(readBuffer is null))
            {
                if (_accPoint.AddrArr.SequenceEqual(readBuffer.Take(_accPoint.AddrArr.Length)))
                {
                    action?.Invoke(readBuffer);
                }
            }
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex,ex.Message);
            return false;
        }
        return true;
    }
    public virtual Task<bool> GetLiveDataAsync(CancellationToken Cancel = default)
    {
        return Task.FromResult(!_accPoint.Stop_dev); 
    }
    public virtual Task<bool> GetHistoryDataAsync(CancellationToken Cancel = default)
    {
        return Task.FromResult(!_accPoint.Stop_dev);
    }
    protected DbParameter CreateDbParameter(string name, object value)
           => new MySqlParameter {
               ParameterName = name,
               Value = value
           };
    protected string PowerHistorySproc => @"CALL `_power`(@id);";
    protected string UpdateInstant => @"update `instant` set datetimestamp = @date,value = case when tag_id = 10 then @data0 else 
                case when tag_id = 11 then @data1 else case when tag_id = 12 then @data2 
                else case when tag_id = 13 then @data3 else value end  end end end WHERE device_id = @id;";
    protected string InsertEnergy => @"insert into energy (inquiry_datetimestamp,Device_id,DateTimeStamp,Ap,An,Rp,Rn) values(@date,@id,@date,@data0,@data1,@data2,@data3);";
    protected string InsertErrors => @"insert into errors (datetimestamp, device_id, error_message) values(@date,@id,@message);";
    protected string InsertPower => @"insert into `power` (device_id, datetimestamp, pi, bad, ap, an, rp, rn) values(@id,@date,@pi,@bad,@data0,@data1,@data2,@data3);
                                      update devices set lastpowerdatetime = (select max(datetimestamp) from power where device_id = @id) WHERE device_id = @id;";
    public int? BytesToAddress(byte[]? buffer) {
        if (buffer is null) {
            throw new NullReferenceException();
        }
        return buffer[0] * 256 + buffer[1];
    }
    public string? BytesToHexString(byte[]? buffer) {
        if (buffer is null) {
            throw new NullReferenceException();
        }
        return Convert.ToHexString(buffer);
    }
}
