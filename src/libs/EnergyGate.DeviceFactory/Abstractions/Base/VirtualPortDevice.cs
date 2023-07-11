using System.Net.NetworkInformation;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Abstractions;
using System.IO.Ports;
using System.Diagnostics;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Services;
using EnergyGate.Common.Options;

namespace EnergyGate.DeviceFactory.Abstractions.Base;

public abstract class VirtualPortDevice : IVirtualPort
{
    public event EventHandler PortStatusChanged;

    private StatusOptions _deviceStatus = new();
    public StatusOptions DeviceStatus
    {
        get => _deviceStatus;
        protected set
        {
            _deviceStatus = value;
            PortStatusChanged?.Invoke(this,new () );//new() { Device = Unit.Port, Id = PortDto?.Id, StatusOptions = DeviceStatus });
        }
    }
    protected readonly IPointDataService? _pointDataService;
    protected VirtualPortDto? _portDTO;
    public VirtualPortDto? PortDto => _portDTO;
    private IVirtualPortConnect _virtualPortConnect;
    public IVirtualPortConnect Connect { get => _virtualPortConnect; private set { _virtualPortConnect = value; } }
    private List<IAccPointDevice>? _points = new();
    public IEnumerable<IAccPointDevice>? AccPoints => _points;
    public VirtualPortDevice(VirtualPortDto? virtualPortDTO, IPointDataService? pointDataService)
    {
       _portDTO = virtualPortDTO; 
        _pointDataService = pointDataService;
        CheckComPortStatus();
        if (DeviceStatus.Status)
        {
            Connect = new VirtualPortConnect(_portDTO?.Name);
        }
    }

    public async Task<bool> Pool(DateTime? energyDate, IEnumerable<(int, DateTime)>? powerDates, CancellationToken Cancel = default)
    {
        var stopWatch = new Stopwatch();
        stopWatch.Start();
        CheckStatus();
        {            
            var queries = new List<IDbCommandContext>();
            foreach (var point in _points)
            {
                point.PointStatusChanged += portDisplayMessage;
                if (DeviceStatus.Status)
                {
                    DateTime? lastPowerDate = null;
                    if (energyDate is null)
                    {
                        try
                        {
                            lastPowerDate = powerDates?.Where(p => p.Item1.Equals(point.AccPointDto.Id)).Single().Item2;
                        }
                        catch (Exception ex) { }
                    }
                    var result = await point.GetDataFromDevice(_virtualPortConnect, energyDate, lastPowerDate, Cancel);
                    if (result.Any())
                    {
                        queries.AddRange(result);
                    }
                }
                else if (point.AccPointDto.IsPoll && energyDate.HasValue)
                {
                    queries.Add(new DbCommandContext(
                        DbCommandType.InsertError,
                        new Dictionary<string, object>()
                        {
                            {"@date", energyDate},
                            {"@message", $"{this}" },
                            { "@id", point.AccPointDto.Id}
                        })
                    );
                }    
                point.PointStatusChanged -= portDisplayMessage;
            }
            if (queries.Count > 0)
            {
                var result = await _pointDataService.ExecuteBatchCommand(queries, Cancel);
                if (result != queries.Count) 
                {
                    DeviceStatus = new(DeviceStatus.Status, $"dbBatchCommand queries send: {queries.Count} execute: {result}");
                }
            }
        }
        stopWatch.Stop();
        DeviceStatus = new(DeviceStatus.Status, $"Период опроса : {stopWatch.Elapsed}");
        return true;
    }
    private void portDisplayMessage(object? sender, EventArgs args)
    {
        DeviceStatus = new(DeviceStatus.Status, sender?.ToString());
    }
    public void AddPoints(IEnumerable<IAccPointDevice>? range) => _points?.AddRange(range);
    
    private void CheckStatus()
    {
        var result = GetIPStatus()?.Result;
        if (DeviceStatus.Status) CheckComPortStatus();
    }
    private void CheckComPortStatus()
    {
        var result = (_portDTO is null) ? false : SerialPort.GetPortNames().Where(p => p.Equals(_portDTO.Name)).Count() > 0;    
        DeviceStatus = new(result, $"SerialPort {(!result ? "not " : "")}found");
        _portDTO.IsPoll = DeviceStatus.Status;
    }
    protected async Task<IPStatus> GetIPStatus()
    {
        var replyStatus = IPStatus.Unknown;
        var message = "";
        try
        {
            var ping = new Ping();
            var pingReply = await ping.SendPingAsync(_portDTO.NetAddress);
            replyStatus = pingReply.Status;
            message = replyStatus.ToString();
        }
        catch (Exception ex)
        {
            message = $"{message}{ex.Message}";
        }
        DeviceStatus = new(replyStatus.Equals(IPStatus.Success), message);
        _portDTO.IsPoll = DeviceStatus.Status;
        return replyStatus;
    }
    public virtual async void RebootDevice() => await Task.Delay(1);
    public override string ToString() => $"{_portDTO} {DeviceStatus.Message}";
}
