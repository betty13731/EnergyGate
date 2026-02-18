using EnergyGate.Common.Abstractions;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Services;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using System.Diagnostics;

namespace EnergyGate.DeviceFactory.Abstractions.Base;

public abstract class VirtualPortDevice : IVirtualPort
{
    public event EventHandler<DeviceStatusChangedEventArgs>? StatusChanged;
    public Unit Unit => Unit.Port;
    public int Id => _portDto.Id;
    public ObjectStatus UnitStatus { get; private set; } = new();
    public Status IsPoll { get; set; } = Status.Unknown;
    private readonly IPointDataService? _pointDataService;
    public PortsFamily Family => _portDto.Family;
    public Intervals ReqInterval => (Intervals)_portDto.ReqInterval;
    protected VirtualPortDto _portDto;   
    
    private IVirtualPortConnect _virtualPortConnect;
    public IVirtualPortConnect Connect
    {
        get => _virtualPortConnect;
        private set 
        {
            _virtualPortConnect = value; 
        } 
    }
    
    private List<IAccPointDevice>? _points = new();
    public IEnumerable<IAccPointDevice>? AccPoints => _points?.AsReadOnly();
    public Status GetStatus() => UnitStatus.ObjStatus;
    public VirtualPortDevice(VirtualPortDto virtualPortDTO, IPointDataService? pointDataService)
    {
        _portDto = virtualPortDTO; 
        _pointDataService = pointDataService;
       
        Connect = new VirtualPortConnect(_portDto?.Name);
    }

    public async Task<Status> Poll(DateTime? energyDate, IEnumerable<(int, DateTime)>? powerDates, CancellationToken Cancel = default)
    {      
        var stopWatch = Stopwatch.StartNew();
       
        var status = CheckStatus();
            var now = DateTime.Now;
            ChangeStatus(Status.IsRunning, $"Опрос : {now}");
        
                    
            var queries = new List<IDbCommandContext>();
      
            foreach (var point in _points)
            {
                point.StatusChanged += DeviceStatusChanged;
                
                if (Connect.GetStatus() is Status.Found)
                {
                    DateTime? lastPowerDate = null;
                    if (energyDate is null)
                    {
                        try
                        {
                            lastPowerDate = powerDates?.Where(p => p.Item1.Equals(point.Id)).Single().Item2;
                        }
                        catch (InvalidOperationException ex) 
                        {
                            lastPowerDate = new(now.Year, now.Month, now.Day, 0, 0, 0);
                        }
                        catch (Exception ex) { }
                    }
                    var result = await point.GetDataFromDevice(_virtualPortConnect, energyDate, lastPowerDate, Cancel);
                    if (result.Any())
                    {
                        queries.AddRange(result);
                    }
                }
                else if ((point.IsPoll is Status.IsPolling) && energyDate.HasValue)
                {
                    queries.Add(new DbCommandContext(
                        DbCommandType.InsertError,
                        new Dictionary<string, object>()
                        {
                            {"@date", energyDate},
                            {"@message", $"{this}" },
                            { "@id", point.Id}
                        })
                    );
                }    
                point.StatusChanged -= DeviceStatusChanged;
            }
            if (queries.Count > 0)
            {
                var result = await _pointDataService.ExecuteBatchCommand(queries, Cancel);
                if (result != queries.Count) 
                {
                    ChangeStatus(null, $"dbBatchCommand queries send: {queries.Count} execute: {result}");
                }
            }
            stopWatch.Stop();
            ChangeStatus(Status.Stopped, $"Период опроса : {stopWatch.Elapsed.ToString(@"d\.hh\:mm\:ss")}");

            return UnitStatus.ObjStatus;
    }
    private void DeviceStatusChanged(object? sender, DeviceStatusChangedEventArgs args)
    {
        if (sender is not IBaseDevice device) return;
	    
         StatusChanged?.Invoke(device, new()
         {
            ParentId = device.Unit == Unit.Point ? Id : 0
         });       
    }
    public void AddPoints(IEnumerable<IAccPointDevice>? range) => _points?.AddRange(range);
    
    protected async Task<Status> CheckStatus()
    {
        var replyStatus = await NetExtensions.GetIPStatus(_portDto.NetAddress);
        ChangeStatus(replyStatus);
        if (replyStatus.ObjStatus is Status.Success) Connect.CheckStatus();
      
        return GetStatus();
    }  
    public virtual async void RebootDevice() => await Task.Delay(1);
    public override string ToString() => $"{_portDto} {UnitStatus.Message}";

    public void ChangeStatus(Status? pStatus, string? pMessage)
    {
        UnitStatus.Change(pStatus, pMessage);
        StatusChanged?.Invoke(this, new());
    }
    public void ChangeStatus(ObjectStatus? ppStatus)
    {
        UnitStatus.Change(ppStatus);
        StatusChanged?.Invoke(this, new());
    }
}
