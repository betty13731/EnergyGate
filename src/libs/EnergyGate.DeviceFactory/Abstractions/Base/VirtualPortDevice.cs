using EnergyGate.Common.Abstractions;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Services;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using System.Diagnostics;

namespace EnergyGate.DeviceFactory.Abstractions.Base;

/// <summary>Базовый цикл опроса точек одного порта и пакетной записи результата.</summary>
public abstract class VirtualPortDevice : IVirtualPort
{
    public event EventHandler<DeviceStatusChangedEventArgs>? StatusChanged;
    public Unit Unit => Unit.Port;
    public int Id => _portDto.Id;
    public string? CoordinatesJson => _portDto.CoordinatesJson;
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
    
    private List<IAccPointDevice>? _points = [];
    public IEnumerable<IAccPointDevice>? AccPoints => _points?.AsReadOnly();
    public Status GetStatus() => UnitStatus.ObjStatus;
   
    public VirtualPortDevice(VirtualPortDto portDto, IVirtualPortConnect portConnect, IPointDataService? pointDataService)
    {
        _portDto = portDto;
        Connect = portConnect;
       
        _pointDataService = pointDataService;
     }
        
    public async Task<Status> Poll(DateTime? energyDate, IEnumerable<(int, DateTime)>? powerDates, CancellationToken Cancel = default)
    {      
            var stopWatch = Stopwatch.StartNew();
       
            var status = await CheckStatus();

            var polltime = DateTime.Now;
            ChangeStatus(Status.IsRunning, $"Опрос: {polltime}");        
                    
            var queries = new List<IDbCommandContext>();
      
            // Приборы упорядочиваются по parity, чтобы минимизировать перенастройку линии.
            foreach (var point in _points.OrderBy(p => p.AccPointDto.Parity))
            {
                if (Cancel.IsCancellationRequested)
                {
                    point.StatusChanged -= DeviceStatusChanged;
                    break;
                }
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
                        catch (InvalidOperationException)
                        {
                            lastPowerDate = new(polltime.Year, polltime.Month, polltime.Day, 0, 0, 0);
                        }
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
            if (!Cancel.IsCancellationRequested)
            {
                if (queries.Count > 0)
                {
                    var result = await _pointDataService.ExecuteBatchCommand(queries, Cancel);
                    if (result != queries.Count)
                    {
                        ChangeStatus(null, $"dbBatchCommand queries send: {queries.Count} execute: {result}");
                    }
                }
            }
            stopWatch.Stop();
            ChangeStatus(Status.Stopped, $"Опрос: {polltime} Период: {stopWatch.Elapsed:d\\.hh\\:mm\\:ss}");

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
        if (replyStatus.ObjStatus is Status.Success)
        {
            var connectStatus = await Connect.CheckStatus();
            Console.WriteLine($"Порт {Id} {Family} {Connect.UnitStatus.Message}");
            ChangeStatus(null,Connect.UnitStatus.Message);
        }
      
        return GetStatus();
    }  
    public override string ToString() => $"{_portDto} {_virtualPortConnect}" ;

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
