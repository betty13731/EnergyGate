using EnergyGate.Common.Contracts.DevicePolling;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Common.Enums;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using EnergyGate.Common.Abstractions;
using EnergyGate.DeviceFactory.Abstractions;
/// <summary>Базовая реализация прибора точки учёта и получения его данных.</summary>
public abstract class AccPointDevice : IAccPointDevice
{
    public event EventHandler<DeviceStatusChangedEventArgs>? StatusChanged;
    public Unit Unit => Unit.Point;
    public int Id => _accPointDto.Id;
    public ObjectStatus UnitStatus { get; private set; } = new();
    public Status IsPoll => _accPointDto.IsPoll ? Status.IsPolling : Status.Unknown;
    public bool IsUpdated { get; set; } = false;
   
    protected DateTime? lastDbExec;    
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
    public Status GetStatus() => UnitStatus.ObjStatus;
    public AccPointDevice(AccPointDto? accPointDto) => _accPointDto = accPointDto;       
    
    public void AddCommands(IPCommands? mCommands) => modelCommands = mCommands;

    public async Task<IEnumerable<DevicePollingResult>> GetDataFromDevice(IVirtualPortConnect virtualPortConnect,
        DateTime? energyDate = null, DateTime? powerDate = null, CancellationToken Cancel = default)
    {        
        var response = new List<DevicePollingResult>();
        ChangeStatus(IsPoll, $"Участвует в опросе: {IsPoll}");
        if (IsPoll is Status.IsPolling)
        {
            var result = await DataWork(virtualPortConnect, energyDate,powerDate, Cancel);
            response.AddRange(result);    
        }
        return response;
    }
    protected virtual async Task<IEnumerable<DevicePollingResult>> DataWork(IVirtualPortConnect virtualPortConnect,
        DateTime? energyDate = null, DateTime? powerDate = null, CancellationToken Cancel = default) =>
        new List<DevicePollingResult>();

    public int? BytesToAddress(byte[]? buffer)
    {
        if (buffer is null)
        {
            throw new NullReferenceException();
        }
        return buffer[0] * 256 + buffer[1];
    }
  
    public override string ToString() => _accPointDto.ToString();
    public virtual DateTime? GetDate()
    {
        return lastDbExec;
    }
    public void ChangeStatus(ObjectStatus? ppStatus)
    {
        UnitStatus.Change(ppStatus);
        StatusChanged?.Invoke(this, new());
    }
    public void ChangeStatus(Status? pStatus, String? pMessage)
    {
        UnitStatus.Change(pStatus,pMessage);
        StatusChanged?.Invoke(this, new());
    }
}