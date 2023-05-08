using System.Net.NetworkInformation;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Abstractions;
using System.IO.Ports;
using System.Diagnostics;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;

namespace EnergyGate.DeviceFactory.Abstractions.Base;

public abstract class VirtualPortDevice : BaseDevice, IVirtualPort
{
    protected readonly IPointDataService? _pointDataService;
    protected VirtualPortDto? _portDTO;
    public VirtualPortDto? PortDto => _portDTO;
    private IVirtualPortConnect _virtualPortConnect;
    public IVirtualPortConnect Connect { get => _virtualPortConnect; private set { _virtualPortConnect = value; } }
    private List<IAccPointDevice>? _points = new();
    public IEnumerable<IAccPointDevice>? AccPoints => _points;
    public VirtualPortDevice(VirtualPortDto? virtualPortDTO, IPointDataService? pointDataService) : base()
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
        if (!DeviceStatus.Status)
        {
            stopWatch.Stop();
            DeviceStatus = new(DeviceStatus.Status, $"Период опроса : {stopWatch.Elapsed}");
            return false;
        }
        {            
            var queries = new List<IDbCommandContext>();
            foreach (var point in _points)
            {
                point.DisplayMessage += portDisplayMessage; 
                DateTime? lastPowerDate = null;
                if (energyDate is null)
                {
                    try
                    {
                        lastPowerDate = powerDates?.Where(p => p.Item1.Equals(point.AccPointDto.Id)).Single().Item2;
                    }
                    catch (Exception ex) { }
                }
                var result = point.GetDataFromDevice(_virtualPortConnect, energyDate, lastPowerDate, Cancel).GetAwaiter().GetResult();
                queries.AddRange(result);
                point.DisplayMessage -= portDisplayMessage;
            }
            if (queries.Count > 0)
            {
                var result = await _pointDataService.ExecuteBatchCommand(queries, Cancel);
                if (result != queries.Count) 
                {
                    DeviceStatus = new(DeviceStatus.Status, $" Error : dbBatchCommand");
                }
            }
        }
        stopWatch.Stop();
        DeviceStatus = new(DeviceStatus.Status, $"Период опроса : {stopWatch.Elapsed}");
        return true;
    }
    private void portDisplayMessage(string text)
    {
        DeviceStatus = new(DeviceStatus.Status, text);
    }
    public void AddPoints(IEnumerable<IAccPointDevice>? range) => _points?.AddRange(range);
    
    private void CheckStatus()
    {
        var result = GetIPStatus()?.Result;
        CheckComPortStatus();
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
    public override string ToString() => $"{_portDTO} {DeviceStatus}";
}
