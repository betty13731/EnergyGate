using System.Net.NetworkInformation;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Abstractions;
using System.IO.Ports;
using System.Diagnostics;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Services;

namespace EnergyGate.DeviceFactory.Abstractions.Base;

public abstract class VirtualPortDevice : IVirtualPort
{
    public event EventHandler<DeviceStatusChangedEventArgs>? StatusChanged;
    public Unit Unit => Unit.Port;
    public int Id => _portDto.Id;
    public bool Status { get; set; } = false;
    public string? Message { get; set; }
    public bool IsPoll { get; set; }
    readonly IPointDataService? _pointDataService;
    public PortsFamily Family => _portDto.Family;
    public int ReqInterval => _portDto.ReqInterval;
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
    public IEnumerable<IAccPointDevice>? AccPoints => _points;

    public VirtualPortDevice(VirtualPortDto virtualPortDTO, IPointDataService? pointDataService)
    {
        _portDto = virtualPortDTO; 
        _pointDataService = pointDataService;
        
        CheckComPortStatus();
        if (Status)
        {
            Connect = new VirtualPortConnect(_portDto?.Name);
        }
    }

    public async Task<bool> Poll(DateTime? energyDate, IEnumerable<(int, DateTime)>? powerDates, CancellationToken Cancel = default)
    {
        var stopWatch = new Stopwatch();
        stopWatch.Start();
        CheckStatus();
        {            
            var queries = new List<IDbCommandContext>();
            var now = DateTime.Now;
            foreach (var point in _points)
            {
                point.StatusChanged += DeviceStatusChanged;
                if (Status)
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
                else if (point.IsPoll && energyDate.HasValue)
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
                    ChangeStatus(Status, $"dbBatchCommand queries send: {queries.Count} execute: {result}");
                }
            }
        }
        stopWatch.Stop();
        ChangeStatus(Status, $"Период опроса : {stopWatch.Elapsed.ToString(@"d\.hh\:mm\:ss")}");
        return true;
    }
    private void DeviceStatusChanged(object? sender, DeviceStatusChangedEventArgs args)
    {
        var device = sender as IBaseDevice;
        StatusChanged?.Invoke(sender, new() {
            ParentId = device.Unit.Equals(Unit.Point) ? Id : 0});
     //   ChangeStatus(Status, sender?.ToString());        
    }
    public void AddPoints(IEnumerable<IAccPointDevice>? range) => _points?.AddRange(range);
    
    private void CheckStatus()
    {
        var result = GetIPStatus()?.Result;
        if (Status) CheckComPortStatus();
    }
    private void CheckComPortStatus()
    {
        var result = SerialPort.GetPortNames().Where(p => p.Equals(_portDto.Name)).Count() > 0;    
        ChangeStatus(result, $"SerialPort {(!result ? "not " : "")}found");
    }
    protected async Task<IPStatus> GetIPStatus()
    {
        var replyStatus = IPStatus.Unknown;
        var message = "";
        try
        {
            var ping = new Ping();
            var pingReply = await ping.SendPingAsync(_portDto.NetAddress);
            replyStatus = pingReply.Status;
            message = replyStatus.ToString();
        }
        catch (Exception ex)
        {
            message = $"{message}{ex.Message}";
        }
        ChangeStatus(replyStatus.Equals(IPStatus.Success), message);
        return replyStatus;
    }
    public virtual async void RebootDevice() => await Task.Delay(1);
    public override string ToString() => $"{_portDto}";
    public void ChangeStatus(bool pStatus, string? pMessage)
    {
        Status = pStatus;
        if (pMessage != null)
        {
            Message = pMessage;
            StatusChanged?.Invoke(this, new());
        }
    }
}
