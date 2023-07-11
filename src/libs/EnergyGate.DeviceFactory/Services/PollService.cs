using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.DeviceFactory.Abstractions;
using EnergyGate.Core.BusinessLogic.Services;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace EnergyGate.DeviceFactory.Services;

public class PollService : IPollService
{
    private readonly IServiceScopeFactory _factory;
    public PollService(IServiceScopeFactory factory)
    {
        _factory = factory;
    }

    public async Task Poll(IEnumerable<IVirtualPort> virtualPorts, DateTime? pollDate, int interval = -1, CancellationToken Cancel = default)
    {
        if (interval.Equals(-1))
        {
            Task.Factory.StartNew(async () =>
            {
                while (!Cancel.IsCancellationRequested)
                {
                    foreach (var port in virtualPorts)
                    {
                        var result = await port.Pool(null, null, Cancel);
                        if (result && port.AccPoints.Where(p => p.AccPointDto.IsUpdated).Any())
                        {
                            var items = (from point in port.AccPoints
                                         where point.AccPointDto.IsUpdated
                                         select point.AccPointDto).ToList();
                            await using AsyncServiceScope asyncScope = _factory.CreateAsyncScope();
                            var service = asyncScope.ServiceProvider.GetRequiredService<IVirtualPortService>();
                            await service.UpdatePoints(items, Cancel);
                        }
                    }
                }
                Console.WriteLine("Exit");
            }, Cancel);
        }
        else
        {
            var count = virtualPorts?.Count() ?? 0;
            if (count <= 0)
            {
                //   stopwatch.Stop();
                return;
            }
            var energyDate = pollDate?.Minute == 56 ? pollDate : null;
            ParallelOptions parallelOptions = new() { MaxDegreeOfParallelism = 10 };
            var countdownEvent = new CountdownEvent(count);
            //  countdownEvent.Reset(count);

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
                if (powerDates is null)
                {
                    context?.Add((port, null));
                }
                else
                {
                    var dates = (from pair in powerDates
                                 join point in port?.AccPoints on pair.id equals point.AccPointDto.Id
                                 select pair).ToList() ?? null;
                    context?.Add((port, dates));
                }
            });
            Parallel.ForEach(context, async (data, token) =>
            {
                var result = await data.port.Pool(energyDate, data.dates, Cancel);
                if (result || Cancel.IsCancellationRequested) countdownEvent.Signal();
            });
            countdownEvent.Wait();
            {
                await using AsyncServiceScope asyncScope = _factory.CreateAsyncScope();
                {
                    var portService = asyncScope.ServiceProvider.GetRequiredService<IVirtualPortService>();
                    virtualPorts?.ToList().ForEach(async port =>
                    {
                        if (port.AccPoints.Where(p => p.AccPointDto.IsUpdated).Any())
                        {
                            var items = (from point in port.AccPoints
                                         where point.AccPointDto.IsUpdated
                                         select point.AccPointDto).ToList();
                            await portService.UpdatePoints(items, Cancel);
                        }
                    });
                }
                if (energyDate != null)
                {
                    var dbService = asyncScope.ServiceProvider.GetRequiredService<IPointDataService>();
                    await dbService.ExecuteBatchCommand(new List<DbCommandContext>()
                        { new DbCommandContext(DbCommandType.InsertInquiry,
                          new Dictionary<string, object>() { { "@date", energyDate } }) }, Cancel);
                }
            }
            countdownEvent.Dispose();
        }
    }
}