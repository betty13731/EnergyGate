using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Common.Enums;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Common.Options;

public abstract class AccPointDevice : IAccPointDevice
{
    public event Action<string>? DisplayMessage;
    public event Action<string>? DisplayError;

    private StatusOptions _deviceStatus = new();
    public StatusOptions DeviceStatus
    {
        get => _deviceStatus;
        protected set
        {
            _deviceStatus = value;
            DisplayMessage?.Invoke($"{this}");
        }
    }
    protected IPCommands? modelCommands;
    private AccPointDto _accPointDto;
    public AccPointDto AccPointDto => _accPointDto;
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
    public AccPointDevice(AccPointDto accPointDto) : base()
    {
        _accPointDto = accPointDto;
    }
    public void AddCommands(IPCommands? mCommands) => modelCommands = mCommands;

    public async Task<IEnumerable<IDbCommandContext>> GetDataFromDevice(IVirtualPortConnect virtualPortConnect,
        DateTime? energyDate = null, DateTime? powerDate=null, CancellationToken Cancel = default)
    {        
        DeviceStatus = new(_accPointDto.IsPoll, $"Участвует в опросе :{_accPointDto.IsPoll}");
        var response = new List<IDbCommandContext>();
        if (DeviceStatus.Status)
        {
            var result = await DataWork(virtualPortConnect, energyDate,powerDate, Cancel);
            response.AddRange(result);    
        }
        return response;
    }
    protected virtual async Task<IEnumerable<IDbCommandContext>> DataWork(IVirtualPortConnect virtualPortConnect,
        DateTime? energyDate = null, DateTime? powerDate = null, CancellationToken Cancel = default) =>
        new List<IDbCommandContext>();

    public int? BytesToAddress(byte[]? buffer)
    {
        if (buffer is null)
        {
            throw new NullReferenceException();
        }
        return buffer[0] * 256 + buffer[1];
    }
  
    public override string ToString() => $"{_accPointDto} {DeviceStatus}";
}
