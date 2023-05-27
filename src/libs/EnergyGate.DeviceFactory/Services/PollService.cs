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

    public async Task TimeTriggerPool(List<IVirtualPort> virtualPorts, DateTime? pollDate, CancellationToken Cancel = default)
    {
        var count = virtualPorts?.Count() ?? 0;
        if (count <= 0)
        {
            //   stopwatch.Stop();
            return;
        }

        ParallelOptions parallelOptions = new() { MaxDegreeOfParallelism = 10 };
        var countdownEvent = new CountdownEvent(count);

        var energyDate = pollDate?.Minute == 56 ? pollDate : null;
        countdownEvent.Reset(count);

        IEnumerable<(int id, DateTime date)>? powerDates = null;
        List<(IVirtualPort port, IEnumerable<(int id, DateTime date)>? dates)> context = new();
        if (energyDate is null)
        {
            //опрос профилей
            await using AsyncServiceScope asyncScope = _factory.CreateAsyncScope();
            var service = asyncScope.ServiceProvider.GetRequiredService<IPointDataService>();
            powerDates = await service.GetLastPowerDates(Cancel);
        }

        virtualPorts?.ForEach(port =>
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
        Parallel.ForEach(context, (data, token) =>
        {
            var result = data.port.Pool(energyDate, data.dates, Cancel).GetAwaiter().GetResult();
            countdownEvent.Signal();
        });
        countdownEvent.Wait();
        virtualPorts?.ForEach(async port =>
        {
            if (port.AccPoints.Where(p => p.AccPointDto.IsUpdated).Any())
            {
                var items = (from point in port.AccPoints
                             where point.AccPointDto.IsUpdated
                             select point.AccPointDto).ToList();
                {
                    await using AsyncServiceScope asyncScope = _factory.CreateAsyncScope();
                    var service = asyncScope.ServiceProvider.GetRequiredService<IVirtualPortService>();
                    await service.UpdatePoints(items, Cancel);
                }
            }
        });
        {
            if (energyDate != null)
            {
                var inquiryContext = new DbCommandContext(DbCommandType.InsertInquiry,
                        new Dictionary<string, object>() { { "@date", energyDate } });
                await using AsyncServiceScope asyncScope = _factory.CreateAsyncScope();
                var service = asyncScope.ServiceProvider.GetRequiredService<IPointDataService>();
                await service.ExecuteBatchCommand(new List<DbCommandContext>() { inquiryContext }, Cancel);
            }
        }
        countdownEvent.Dispose();
    }
    public async Task PollInfinite(IEnumerable<IVirtualPort> virtualPorts, CancellationToken Cancel = default)
    {
        Task.Factory.StartNew(async () =>
        {
            while (!Cancel.IsCancellationRequested)
            {
                foreach (var port in virtualPorts)
                {
                    var result = port.Pool(null, null, Cancel).GetAwaiter().GetResult();
                    if (port.AccPoints.Where(p => p.AccPointDto.IsUpdated).Any())
                    {
                        var items = (from point in port.AccPoints
                                     where point.AccPointDto.IsUpdated
                                     select point.AccPointDto).ToList();
                        await using AsyncServiceScope asyncScope = _factory.CreateAsyncScope();
                        var service = asyncScope.ServiceProvider.GetRequiredService<IVirtualPortService>();
                        await service.UpdatePoints(items, Cancel);
                    }
                }
                await Task.Delay(1000);
            }
            Console.WriteLine("Exit");
        }, Cancel);
    }
}