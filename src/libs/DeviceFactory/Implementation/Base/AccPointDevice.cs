using EnergyGate.DeviceFactory.Abstractions;
using Microsoft.Extensions.Logging;
using EnergyGate.Domen;
using EnergyGate.EntityFramework;

public class AccPointDevice : BaseDevice, IAccPointDevice
{
    public event Action<string> DisplayMessage;
    public event Action<string> DisplayError;
    protected IVirtualPortConnect? _virtualPortConnect;
    protected IPCommands? modelCommands;
    protected AccPoint _accPoint;
  
    protected double Ktu { get; set; }
    protected double Kti { get; set; }
    protected double Kt => Ktu * Kti;
    protected int? VarIspoln { get; set; } = 0;
    protected int? ConstAcc { get; set; } = 1000;
    protected string? SerialNumber { get; set; } = string.Empty;
    protected bool? IsHistory { get; set; } = false;
    protected int? MemSize { get; set; } = 0;
    protected int? Tintegr { get; set; } = 60;
    public PointsFamily Family { get; protected set; }
    public AccPointDevice(AccPoint accPoint, IVirtualPortConnect? virtualPortConnect, ILogger<IBaseDevice> logger) : base(logger)
    {
        _accPoint = accPoint;
        _virtualPortConnect = virtualPortConnect;
    }
    public void AddCommands(IPCommands? mCommands)
    {
        modelCommands = mCommands;
    }
   
    protected virtual void ApplyAccSerialOptions() { }
    public async Task<IEnumerable<PointDbCommandContext>> GetLiveData(DateTime? date = null, CancellationToken token = default)
    {        
        DeviceStatus.SetStatus(!_accPoint.Stop_dev);
        var response = new List<PointDbCommandContext>();
        if (DeviceStatus.Status)
        {
            var result = await LiveDataWork(date, token);
            response.AddRange(result);    
        }
        return response;
    }
    protected virtual async Task<IEnumerable<PointDbCommandContext>> LiveDataWork(DateTime? date = null, CancellationToken token=default) =>
        new List<PointDbCommandContext>();

    public async Task<IEnumerable<PointDbCommandContext>> GetHistoryData(CancellationToken token=default)
    {
        DeviceStatus.SetStatus(!_accPoint.Stop_dev);
        var response = new List<PointDbCommandContext>();
        if (DeviceStatus.Status)
        {
            var result = await HistoryDataWork(token);
            response.AddRange(result);
        }
        return response;
    }
    protected virtual async Task<IEnumerable<PointDbCommandContext>> HistoryDataWork(CancellationToken token=default) =>
        new List<PointDbCommandContext>();

    public int? BytesToAddress(byte[]? buffer)
    {
        if (buffer is null)
        {
            throw new NullReferenceException();
        }
        return buffer[0] * 256 + buffer[1];
    }
    public string? BytesToHexString(byte[]? buffer)
    {
        if (buffer is null)
        {
            throw new NullReferenceException();
        }
        return Convert.ToHexString(buffer);
    }
    public override string ToString() =>
        $"{_accPoint} {DeviceStatus}";
}
