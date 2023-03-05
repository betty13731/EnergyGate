using EnergyGate.DeviceFactory.Abstractions;
using Microsoft.Extensions.Logging;
using System.Net.NetworkInformation;
using EnergyGate.Domen;
using System.IO.Ports;
namespace EnergyGate.DeviceFactory.Implementation;

public class VirtualPortDevice : BaseDevice,IVirtualPort
{
    protected VirtualPort? portDTO;
    public bool Status { get => CheckStatus();}
    private IVirtualPortConnect? _connect;
    public IVirtualPortConnect Connect { get => _connect; private set { _connect = value; }}
    protected List<IAccPointDevice> _points;
    public VirtualPortDevice(VirtualPort? virtualPortDTO, ILogger<IBaseDevice> logger):base(logger)
    {
        portDTO = virtualPortDTO;
        if (portDTO != null)
        {           
           if (SerialPort.GetPortNames().Where(p=> p.Equals(portDTO.Name)).Count() > 0)
           {
                Connect = new VirtualPortConnect(portDTO.Name,logger);
           }
        }
        _points = new List<IAccPointDevice>();
    }
    public async Task Pool(CancellationToken Cancel = default) 
    {
        if (portDTO.ReqInterval == -1)
        {
                foreach (var point in _points) {
                    if (Cancel.IsCancellationRequested) break;
                    var result = await point?.GetLiveDataAsync(Cancel);

                    Task.Delay(_connect.Options.SleepConnect,Cancel);
                    result = await point?.GetHistoryDataAsync(Cancel);
                }           
        }
    }
    public void AddPoints(IEnumerable<IAccPointDevice>? range)
    {
       _points.AddRange(range);
    }
    private bool CheckStatus()
    {
        return GetIPStatus().Result.Equals(IPStatus.Success);
    }
    protected async Task<IPStatus> GetIPStatus()
    {
        var replyStatus = IPStatus.Unknown;
        var message = $"{portDTO} Status:";
        try
        {
            var ping = new Ping();
            var pingReply = await ping.SendPingAsync(portDTO.NetAddress);
            replyStatus = pingReply.Status;
            message = $"{message}{replyStatus}";
        }
        catch (Exception ex)
        {
            message = $"{message}{ex.Message}";
        }
        _logger?.LogInformation(message);
        return replyStatus;
    }
    public virtual async void RebootDevice() { await Task.Delay(1); }
    public ICollection<IAccPointDevice> AccPoints { get; private set; }
}
