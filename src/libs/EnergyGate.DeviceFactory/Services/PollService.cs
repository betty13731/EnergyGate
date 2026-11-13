using EnergyGate.Common.Enums;
using EnergyGate.Common.Options;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Services;
using EnergyGate.DeviceFactory.Abstractions;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using EnergyGate.DeviceFactory.Implementation.Factory;
using Microsoft.Extensions.DependencyInjection;

namespace EnergyGate.DeviceFactory.Services;

/// <summary>Координирует создание портов и циклический либо периодический опрос.</summary>
public class PollService : IPollService
{
    private readonly IServiceScopeFactory _factory;
    public PollService(IServiceScopeFactory factory)
    {
        _factory = factory;
    }
    public async Task<List<IVirtualPort>> GetPorts(PortsFamily family, CancellationToken Cancel = default)
    {
        var result = new List<IVirtualPort>();
        await using AsyncServiceScope asyncScope = _factory.CreateAsyncScope();

        var dbOptions = asyncScope.ServiceProvider.GetRequiredService<DbConnectionOptions>();
        var serverStatus = await dbOptions.GetServerStatus();

        if (serverStatus.ObjStatus is Status.Success)
        {
            var portService = asyncScope.ServiceProvider.GetRequiredService<IVirtualPortService>();
            var deviceFactory = asyncScope.ServiceProvider.GetService(typeof(EnergyDeviceFactory)) as EnergyDeviceFactory;
            var ports = await portService.GetAllPorts(Cancel);
            if (ports.Any())
            {
                ports.Where(p => p != null && !p.Family.Equals(family)).ToList()
                .ForEach(port =>
                {
                    result?.Add(deviceFactory.GetPortDevice(port));
                });
            }
        }
        return result;
    }
    public async Task Poll(IEnumerable<IVirtualPort> virtualPorts, DateTime? pollDate, Intervals interval = Intervals.Cycled, CancellationToken Cancel = default)
    {
        switch(interval)
        {
            case Intervals.Cycled:
                Task.Factory.StartNew(async () =>
                {
                    while (!Cancel.IsCancellationRequested)
                    {
                        foreach (var port in virtualPorts)
                        {
                            if (Cancel.IsCancellationRequested) 
                            {
                                break;
                            }
                            var result = await port.Poll(null, null, Cancel);
                            if (result is Status.Stopped && port.AccPoints.Any(p => p.IsUpdated))
                            {
                                var items = (from point in port.AccPoints
                                             where point.IsUpdated
                                             select point.AccPointDto).ToList();
                                await using AsyncServiceScope asyncScope = _factory.CreateAsyncScope();
                                var service = asyncScope.ServiceProvider.GetRequiredService<IVirtualPortService>();
                                await service.UpdatePoints(items, Cancel);
                            }
                        }
                        Task.Delay(1000, Cancel);
                    }
                    Console.WriteLine("Exit");
                }, Cancel);

                Console.WriteLine("Cycled polling started");
                break;
            case Intervals.Timered:
                {
                    var count = virtualPorts?.Count() ?? 0;
                    var energyDate = pollDate?.Minute == (int)TimerPolling.Energy ? pollDate : null;
                    ParallelOptions parallelOptions = new() { MaxDegreeOfParallelism = 10 };
                    var countdownEvent = new CountdownEvent(count);

                    IEnumerable<(int id, DateTime date)>? powerDates = null;
                    List<(IVirtualPort port, IEnumerable<(int id, DateTime date)>? dates)> context = new();

                    if (energyDate is null)
                    {
                        //опрос профилей
                        await using AsyncServiceScope asyncScope = _factory.CreateAsyncScope();
                        var service = asyncScope.ServiceProvider.GetRequiredService<IPointDataService>();
                        powerDates = await service.GetLastPowerDates(Cancel);
                    }

                    virtualPorts?.ToList().ForEach(port =>
                    {
                        context?.Add((port,
                           (powerDates is null) ? powerDates
                                : (from pair in powerDates
                                   join point in port?.AccPoints
                           on pair.id equals point.Id
                                   select pair).ToList())
                        );
                    });
                    Parallel.ForEach(context, async (data, token) =>
                    {
                        var result = await data.port.Poll(energyDate, data.dates, Cancel);
                        if (result is Status.Stopped || Cancel.IsCancellationRequested) countdownEvent.Signal();
                    });
                    countdownEvent.Wait();
                    {
                        await using AsyncServiceScope asyncScope = _factory.CreateAsyncScope();

                        var portService = asyncScope.ServiceProvider.GetRequiredService<IVirtualPortService>();
                        virtualPorts?.ToList().ForEach(async port =>
                        {
                            var items = (from point in port.AccPoints
                                         where point.IsUpdated
                                         select point.AccPointDto).ToList();
                            await portService.UpdatePoints(items, Cancel);
                        });
                        if (energyDate != null)
                        {
                            var dbService = asyncScope.ServiceProvider.GetRequiredService<IPointDataService>();
                            await dbService.ExecuteBatchCommand(new List<DbCommandContext>()
                        { new DbCommandContext(DbCommandType.InsertInquiry,
                          new Dictionary<string, object>() {{"@date", energyDate}})}, Cancel);
                        }
                    }
                    countdownEvent.Dispose();
                }
                Console.WriteLine("Timered polling started");
                break;
            default:
                Console.WriteLine("Unknown polling type");
                break;
        }
    }
}
