using EnergyGate.DeviceFactory.Abstractions;
using Microsoft.Extensions.Logging;
using System.Net.NetworkInformation;
using EnergyGate.Domen;
using System.IO.Ports;
using EnergyGate.EntityFramework;
using EnergyGate.EntityFramework.Abstractions;

namespace EnergyGate.DeviceFactory.Implementation.Base;

public class VirtualPortDevice : BaseDevice, IVirtualPort
{
    protected readonly IPointDbHelper _dbHelper;
    protected VirtualPort? portDTO;
    private IVirtualPortConnect _connect;
    public IVirtualPortConnect Connect { get => _connect; private set { _connect = value; } }
    private List<IAccPointDevice> _points = new();
    public VirtualPortDevice(VirtualPort? virtualPortDTO, IPointDbHelper dbHelper, ILogger<IBaseDevice> logger) : base(logger)
    {
        portDTO = virtualPortDTO;
        _dbHelper = dbHelper;
        if (CheckComPortStatus())
        {
            Connect = new VirtualPortConnect(portDTO?.Name);
        }
    }
   
    public async Task Pool(CancellationToken Cancel = default)
    {
        CheckStatus();
        if (!DeviceStatus.Status) return;
        //if (portDTO?.ReqInterval == -1)
        //{
        //    foreach (var point in _points)
        //    {
        //        if (Cancel.IsCancellationRequested) break;
        //        var result = point?.GetLiveData();

        //        Task.Delay(Connect.Options.SleepConnect, Cancel);
        //        result = await point?.GetHistoryData();
        //    }
        //    return;
        //}

        {
            var queries = new List<PointDbCommandContext>();

            foreach (var point in _points) 
            {
                var result = point.GetLiveData(null,Cancel).GetAwaiter().GetResult();
                if (result !=null)
                {
                    queries.AddRange(result);
                }
            }
            if (queries.Count > 0) {
                var result = await _dbHelper.ExecuteBatchCommand(queries, Cancel);
            }
        }
    }
    public void AddPoints(IEnumerable<IAccPointDevice>? range)
    {
        _points.AddRange(range);
    }
    private void CheckStatus()
    {
        var result = GetIPStatus()?.Result;
        CheckComPortStatus();
    }
    private bool CheckComPortStatus() {
        var result = false;
        if (portDTO != null) result = SerialPort.GetPortNames().Where(p => p.Equals(portDTO.Name)).Count() > 0;
        DeviceStatus.AppendStatus(result,$"SerialPort {(!result ? "not ":"")}found");
        _logger?.LogInformation(ToString());
        return result;
    }
    protected async Task<IPStatus> GetIPStatus()
    {
        var replyStatus = IPStatus.Unknown;
        var message = "";
        try
        {
            var ping = new Ping();
            var pingReply = await ping.SendPingAsync(portDTO.NetAddress);
            replyStatus = pingReply.Status;
            message = replyStatus.ToString();
        }
        catch (Exception ex)
        {
            message = $"{message}{ex.Message}";
        }
        DeviceStatus.SetStatus(replyStatus.Equals(IPStatus.Success), message); 
        _logger?.LogInformation(ToString());
        return replyStatus;
    }
    public virtual async void RebootDevice() { await Task.Delay(1); }

    public override string ToString()
    {
        return $"{portDTO} {DeviceStatus}";
    }
}
