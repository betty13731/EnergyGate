using System.Net.NetworkInformation;
using EnergyGate.Common.Options;
using EnergyGate.DeviceFactory.Implementation.Factory;
using System.Diagnostics;
using EnergyGate.Common.Enums;
using Microsoft.Extensions.DependencyInjection;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.DeviceFactory.Abstractions;
using Microsoft.Extensions.Hosting;
using CommunityToolkit.Mvvm.Messaging;
using EnergyGate.Apps.CommunityWpfClient.Entities.Device;
using RTools_NTS.Util;

namespace EnergyGate.Apps.CommunityWpfClient.Services;

public class DevicesService : IHostedService
{
    private readonly IMessenger _messenger;
    private readonly IServiceScopeFactory _factory;
    private ITimeService? _timeService;  
    private const string Title = "Опрос электросчетчиков.";
    private List<IVirtualPort> virtualPorts = new ();
    private Stopwatch stopWatch = new ();
    private bool _isStarted = false;
    private int _pollType = 0;
    private bool _isPortsInit = false;

    public DevicesService(IServiceScopeFactory factory,ITimeService timeService,IMessenger messenger)
    {
        _messenger = messenger;
        _timeService = timeService;
        _factory = factory;
        _messenger.Register<DeviceItemsRequestMessage>(this, async (r, m) =>
        {
            if (_isPortsInit) return;
            await using AsyncServiceScope asyncScope = _factory.CreateAsyncScope();

            var dbOptions = asyncScope.ServiceProvider.GetService(typeof(DbConnectionOptions));
            if (dbOptions != null)
            {
                if (!(dbOptions is DbConnectionOptions)) return;
                {
                    var serverStatus = await GetIPStatus(((DbConnectionOptions)dbOptions).Server);
                    if (!serverStatus.Equals(IPStatus.Success)) return;
                }

                var portService = asyncScope.ServiceProvider.GetRequiredService<IVirtualPortService>();
                var deviceFactory = asyncScope.ServiceProvider.GetService(typeof(EnergyDeviceFactory)) as EnergyDeviceFactory;
                var ports = await portService.GetAllPorts(new CancellationToken());
                if (ports.Any())
                {
                    ports.Where(p => p != null && !p.TypeVirtualPort.Equals(PortsFamily.UNKNOWN)).ToList()
                    .ForEach(port =>
                    {
                        virtualPorts?.Add(deviceFactory.GetPortDevice(port));
                    });
                    var items = virtualPorts.Select(p => new DeviceItem() { Device = Unit.Port, Id = p.PortDto.Id, StatusOptions = p.DeviceStatus }).ToList();
                    m.Reply(items); 
                    virtualPorts?.ForEach(port => { port.PortStatusChanged += DisplayDeviceStatus; });
                    _isPortsInit = true;
                }
            }
        });
    }   

    private void DisplayDeviceStatus(object? sender, EventArgs? args)
    {
        if (sender != null)
        {
            if (sender is IVirtualPort) 
                _messenger.Send(new DeviceItemMessage(new DeviceItem() {Device = Unit.Port,Id = (sender as IVirtualPort).PortDto.Id,StatusOptions = (sender as IBaseDevice).DeviceStatus }));
            else if (sender is IAccPointDevice) 
                _messenger.Send(new DeviceItemMessage(new DeviceItem() { Device = Unit.Point, Id = (sender as IAccPointDevice).AccPointDto.Id, StatusOptions = (sender as IBaseDevice).DeviceStatus }));
        }
    }
    public Task StartAsync(CancellationToken token = default)
    {
        //if (_logger != null) _logger.LogInformation($"{this} Started");
        Action action = () =>
        {
            RunAsync(token);
        };
        Task.Run(action, token);
        return Task.CompletedTask;
      //  await RunAsync(token);
    }
    public async Task StopAsync(CancellationToken token = default)
    {
        //using (token)
        //{
        //    token?.Cancel();
        //}
        //cs = null;
        //if (_logger != null) _logger.LogInformation($"{this} Stopped");
    }

    private async Task RunAsync(CancellationToken token = default)
    {
       
        while (!token.IsCancellationRequested)
        {
            try
            {
                if (_isStarted) continue;
             
                if (_isPortsInit)
                {
                    _timeService.OnTimeTriggered += async (s, e) =>
                    {
                        var isRunning = stopWatch.IsRunning;
                        if (isRunning)
                        {
                            await Task.Delay(1000);
                        }
                        else
                        {
                            stopWatch.Restart();
                            await using AsyncServiceScope asyncScope = _factory.CreateAsyncScope();
                            var pollService = asyncScope.ServiceProvider.GetRequiredService<IPollService>();
                            await pollService.Poll(virtualPorts.Where(p => p.PortDto.ReqInterval.Equals(15)).ToList(), e.PollTime, 15, token)
                                .ContinueWith(d =>
                            {
                                var poll_message = $"Start: {e.PollTime} Stop: {DateTime.Now} Interval: {stopWatch.Elapsed}";
                              //  ShowInfo(trayIcon, poll_message);
                                Console.WriteLine(poll_message);
                                stopWatch.Stop();
                            });
                        }
                    };

                    await _timeService.StartAsync(token);
                    if (!_pollType.Equals(2))
                    {
                        await using AsyncServiceScope asyncScope = _factory.CreateAsyncScope();
                        var pollService = asyncScope.ServiceProvider.GetRequiredService<IPollService>();
                        await pollService.Poll(virtualPorts.Where(p => p.PortDto.TypeVirtualPort is PortsFamily.USR && p.PortDto.ReqInterval.Equals(-1)).ToList(), null, -1, token);
                    }
                    _isStarted = true;
                }              
            }
            catch (Exception exception)
            {
                Console.WriteLine($"Exception: {exception}");
            }
        }
        virtualPorts?.ForEach(port => { port.PortStatusChanged -= DisplayDeviceStatus; });
    }
    private async Task<IPStatus> GetIPStatus(string ip) {
        var replyStatus = IPStatus.Unknown;
        var message = $"{ip} Status:";
        try {
            var ping = new Ping();
            var pingReply = await ping.SendPingAsync(ip);
            replyStatus = pingReply.Status;
            message = $"{message}{replyStatus}";
        }
        catch (Exception ex) {
            message = $"{message}{ex.Message}";
        }
        return replyStatus;
    }
}