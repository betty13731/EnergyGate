using System.Net.NetworkInformation;
using EnergyGate.Common.Options;
using EnergyGate.DeviceFactory.Implementation.Factory;
using System.Diagnostics;
using EnergyGate.Common.Enums;
using Microsoft.Extensions.DependencyInjection;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.DeviceFactory.Abstractions;
using CommunityToolkit.Mvvm.Messaging;
using EnergyGate.Clients.Models;
using Microsoft.Extensions.Logging;
using EnergyGate.Clients.Abstractions;
namespace EnergyGate.Clients.Services;

public class DevicesProcessingService : IScopedProcessingService
{
    private readonly IMessenger _messenger;
    private readonly IServiceScopeFactory _factory;
    private readonly ITimeService? _timeService;  
    private const string Title = "Опрос электросчетчиков.";
    private readonly List<IVirtualPort> virtualPorts = new ();
    private readonly Stopwatch stopWatch = new ();
    private bool _isStarted = false;
    private readonly int _pollType = 0;
    private bool _isPortsInit = false;
    private readonly ILogger<DevicesProcessingService> _logger;
    public DevicesProcessingService(IServiceScopeFactory factory,ITimeService timeService,IMessenger messenger,
         ILogger<DevicesProcessingService> logger)
    {
        _logger = logger;
        _messenger = messenger;
        _timeService = timeService;
        _factory = factory;
       
        _messenger.Register<DeviceItemsRequestMessage>(this, async (r, m) =>
        {
            var items = virtualPorts.Select(p => new DeviceItem()
                {
                    Status = p.Status,
                    Id = p.Id,
                    Unit = p.Unit,
                    Description = p.ToString(),
                    Message = p.Message
                });
                m.Reply(items);            
        });
    }   

    private void DeviceStatusChanged(object? sender, DeviceStatusChangedEventArgs? args)
    {
        if (sender != null)
        {        
            var device = sender as IBaseDevice;
            if (!device.Unit.Equals(Unit.Point))
            {
                try
                {
                    _logger.LogInformation($"{sender} {device.Message}");

                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Exception:{ex.Message} {ex.StackTrace}");
                }
            }
           
            _messenger.Send(new DeviceItemMessage(new DeviceItem()
            {
                Status = device.Status,
                Id = device.Id,
                Unit = device.Unit,
                ParentId = device.Unit.Equals(Unit.Point) ? args.ParentId : 0,
                Message = device.Unit.Equals(Unit.Point) ? sender.ToString() : device.Message 
            }));
        }
    }

    public async Task DoWorkAsync(CancellationToken token = default)
    {       
        while (!token.IsCancellationRequested)
        {
            try
            {
                if (_isStarted) await Task.Delay(Timeout.Infinite, token); 
                if (!_isPortsInit)
                {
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
                            ports.Where(p => p != null && !(p.Family is PortsFamily.UNKNOWN)).ToList()
                            .ForEach(port =>
                            {
                                virtualPorts?.Add(deviceFactory.GetPortDevice(port));
                            });
                        
                            virtualPorts?.ForEach(port => { port.StatusChanged += DeviceStatusChanged; });
                            _messenger.Send(new DevicesProcessingInitMessage());
                            _isPortsInit = true;
                        }
                    }
                }
                else
                {
                    _timeService.OnTimeTriggered += async (s, e) =>
                    {
                        if (stopWatch.IsRunning)
                        {
                            await Task.Delay(1000);
                        }
                        else
                        {
                            stopWatch.Restart();
                            await using AsyncServiceScope asyncScope = _factory.CreateAsyncScope();
                            var pollService = asyncScope.ServiceProvider.GetRequiredService<IPollService>();
                            var list = new List<IVirtualPort>();
                            list.Add(virtualPorts.Where(p => p.ReqInterval.Equals(15)).FirstOrDefault());

                            //await pollService.Poll(list,e.PollTime, 15, token)
                                    await pollService.Poll(virtualPorts.Where(p => p.ReqInterval.Equals(15) ).ToList(), e.PollTime, 15, token)
                                   .ContinueWith(d =>
                            {
                                var poll_message = $"Start: {e.PollTime} Stop: {DateTime.Now} Interval: {stopWatch.Elapsed.ToString(@"\.hh\:mm\:ss")}";
                                //  ShowInfo(trayIcon, poll_message);
                                _logger.LogInformation(poll_message);
                                stopWatch.Stop();
                            });
                        }
                    };

                    await _timeService.StartAsync(token);
                    if (!_pollType.Equals(2))
                    {
                        await using AsyncServiceScope asyncScope = _factory.CreateAsyncScope();
                        var pollService = asyncScope.ServiceProvider.GetRequiredService<IPollService>();
                        await pollService.Poll(virtualPorts.Where(p => p.Family is PortsFamily.USR && p.ReqInterval.Equals(-1)).ToList(), null, -1, token);
                    }
                    _isStarted = true;
                }              
            }
            catch (Exception exception)
            {
                _logger.LogInformation($"Exception: {exception}");
            }
        }
        virtualPorts?.ForEach(port => { port.StatusChanged -= DeviceStatusChanged; });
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