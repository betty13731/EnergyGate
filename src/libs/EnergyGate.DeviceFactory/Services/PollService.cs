using EnergyGate.Common.Contracts.DevicePolling;
using EnergyGate.Common.Enums;
using EnergyGate.DeviceFactory.Abstractions;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using EnergyGate.DeviceFactory.Implementation.Factory;

namespace EnergyGate.DeviceFactory.Services;

/// <summary>Координирует создание портов и циклический либо периодический опрос.</summary>
public class PollService : IPollService
{
    private readonly IDeviceDataGateway _deviceDataGateway;
    private readonly EnergyDeviceFactory _deviceFactory;

    public PollService(IDeviceDataGateway deviceDataGateway, EnergyDeviceFactory deviceFactory)
    {
        _deviceDataGateway = deviceDataGateway;
        _deviceFactory = deviceFactory;
    }
    public async Task<List<IVirtualPort>> GetPorts(PortsFamily family, CancellationToken Cancel = default)
    {
        var result = new List<IVirtualPort>();
        var databaseAvailability = await _deviceDataGateway.CheckDatabaseAvailabilityAsync(Cancel);

        if (databaseAvailability.IsConnectionAvailable)
        {
            var ports = await _deviceDataGateway.GetPortsAsync(Cancel);
            if (ports is null)
                throw new InvalidOperationException("The device-data gateway returned no port configuration.");

            if (ports.Any())
            {
                ports.Where(p => p != null && !p.Family.Equals(family)).ToList()
                .ForEach(port =>
                {
                    var device = _deviceFactory.GetPortDevice(port);
                    if (device is not null)
                        result.Add(device);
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
                                await _deviceDataGateway.UpdatePointsAsync(items, Cancel);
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
                        powerDates = await _deviceDataGateway.GetLastPowerDatesAsync(Cancel);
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
                        virtualPorts?.ToList().ForEach(async port =>
                        {
                            var items = (from point in port.AccPoints
                                         where point.IsUpdated
                                         select point.AccPointDto).ToList();
                            await _deviceDataGateway.UpdatePointsAsync(items, Cancel);
                        });
                        if (energyDate != null)
                        {
                            var inquiryBatch = DevicePollingBatch.Create([
                                DevicePollingResult.Create(DbCommandType.InsertInquiry, ("@date", energyDate.Value))
                            ]);
                            var acknowledgement = await _deviceDataGateway.SavePollingBatchAsync(inquiryBatch, Cancel);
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
