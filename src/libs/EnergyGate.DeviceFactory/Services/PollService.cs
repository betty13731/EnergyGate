using EnergyGate.Common.Contracts.DevicePolling;
using EnergyGate.Common.Enums;
using EnergyGate.DeviceFactory.Abstractions;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using EnergyGate.DeviceFactory.Implementation.Factory;
using Microsoft.Extensions.Logging;

namespace EnergyGate.DeviceFactory.Services;

/// <summary>Координирует создание портов и циклический либо периодический опрос.</summary>
public class PollService : IPollService
{
    private const int MaxDegreeOfParallelism = 20;
    private static readonly TimeSpan CycledPollInterval = TimeSpan.FromSeconds(1);

    private readonly IPollingDataGateway _pollingDataGateway;
    private readonly EnergyDeviceFactory _deviceFactory;
    private readonly ILogger<PollService> _logger;

    public PollService(
        IPollingDataGateway pollingDataGateway,
        EnergyDeviceFactory deviceFactory,
        ILogger<PollService> logger)
    {
        _pollingDataGateway = pollingDataGateway;
        _deviceFactory = deviceFactory;
        _logger = logger;
    }
    public async Task<List<IVirtualPort>> GetPorts(PortsFamily family, CancellationToken Cancel = default)
    {
        var ports = await _pollingDataGateway.GetPortsAsync(Cancel)
            ?? throw new InvalidOperationException("The device-data gateway returned no port configuration.");

        var result = new List<IVirtualPort>();
        foreach (var port in ports.Where(p => p != null && !p.Family.Equals(family)))
        {
            var device = _deviceFactory.GetPortDevice(port);
            if (device is not null)
                result.Add(device);
        }
        return result;
    }
    public async Task Poll(
        IEnumerable<IVirtualPort> virtualPorts,
        DateTime? pollDate,
        Intervals interval = Intervals.Cycled,
        CancellationToken Cancel = default)
    {
        try
        {
            Cancel.ThrowIfCancellationRequested();
            var ports = virtualPorts?.ToList() ?? [];

            switch (interval)
            {
                case Intervals.Cycled:
                    await PollCycledAsync(ports, Cancel);
                    break;
                case Intervals.Timered:
                    await PollTimeredAsync(ports, pollDate, Cancel);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(interval), interval, "Unknown polling interval.");
            }

            Cancel.ThrowIfCancellationRequested();
        }
        catch (OperationCanceledException exception) when (Cancel.IsCancellationRequested)
        {
            _logger.LogDebug(exception, "Polling cancelled for interval {PollingInterval}", interval);
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Polling failed for interval {PollingInterval}", interval);
        }
    }

    private async Task PollCycledAsync(IReadOnlyList<IVirtualPort> ports, CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(CycledPollInterval);

        do
        {
            await PollPortsAsync(ports, null, null, cancellationToken);
        }
        while (await timer.WaitForNextTickAsync(cancellationToken));
    }

    private async Task PollTimeredAsync(
        IReadOnlyList<IVirtualPort> ports,
        DateTime? pollDate,
        CancellationToken cancellationToken)
    {
        var energyDate = pollDate?.Minute == (int)TimerPolling.Energy ? pollDate : null;
        var powerDates = energyDate is null
            ? (await _pollingDataGateway.GetLastPowerDatesAsync(cancellationToken)).ToList()
            : null;

        await PollPortsAsync(ports, energyDate, powerDates, cancellationToken);

        if (energyDate is not null)
        {
            var inquiryBatch = DevicePollingBatch.Create([
                DevicePollingResult.Create(DbCommandType.InsertInquiry, ("@date", energyDate.Value))
            ]);
            await _pollingDataGateway.SavePollingBatchAsync(inquiryBatch, cancellationToken);
        }
    }

    private async Task PollPortsAsync(
        IReadOnlyList<IVirtualPort> ports,
        DateTime? energyDate,
        IReadOnlyList<(int id, DateTime date)>? powerDates,
        CancellationToken cancellationToken)
    {
        await Parallel.ForEachAsync(
            ports,
            new ParallelOptions
            {
                CancellationToken = cancellationToken,
                MaxDegreeOfParallelism = MaxDegreeOfParallelism
            },
            async (port, token) =>
            {
                try
                {
                    var portPowerDates = powerDates?.Where(pair =>
                        port.AccPoints?.Any(point => point.Id == pair.id) == true).ToList();
                    await port.Poll(energyDate, portPowerDates, token);
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    _logger.LogError(exception, "Polling failed for virtual port {PortId}", port.Id);
                    port.ChangeStatus(Status.Failed, $"Polling failed: {exception.Message}");
                }
            });

        await SaveUpdatedPointsAsync(ports, cancellationToken);
    }

    private async Task SaveUpdatedPointsAsync(
        IReadOnlyList<IVirtualPort> ports,
        CancellationToken cancellationToken)
    {
        foreach (var port in ports)
        {
            var items = port.AccPoints?
                .Where(point => point.IsUpdated)
                .Select(point => point.AccPointDto)
                .ToList();

            if (items is not { Count: > 0 })
                continue;

            try
            {
                await _pollingDataGateway.UpdatePointsAsync(items, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Saving updated points failed for virtual port {PortId}", port.Id);
            }
        }
    }
}
