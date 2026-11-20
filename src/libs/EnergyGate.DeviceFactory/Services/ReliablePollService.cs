using EnergyGate.Common.Contracts.DevicePolling;
using EnergyGate.Common.Enums;
using EnergyGate.DeviceFactory.Abstractions;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using EnergyGate.DeviceFactory.Implementation.Factory;
using Microsoft.Extensions.Logging;

namespace EnergyGate.DeviceFactory.Services;

/// <summary>
/// Ожидаемая реализация опроса без fire-and-forget задач и блокирующих ожиданий.
/// </summary>
public sealed class ReliablePollService : IPollService
{
    private const int MaxDegreeOfParallelism = 10;
    private static readonly TimeSpan CycledPollInterval = TimeSpan.FromSeconds(1);

    private readonly IDeviceDataGateway _deviceDataGateway;
    private readonly EnergyDeviceFactory _deviceFactory;
    private readonly ILogger<ReliablePollService> _logger;

    public ReliablePollService(
        IDeviceDataGateway deviceDataGateway,
        EnergyDeviceFactory deviceFactory,
        ILogger<ReliablePollService> logger)
    {
        _deviceDataGateway = deviceDataGateway;
        _deviceFactory = deviceFactory;
        _logger = logger;
    }

    public async Task<List<IVirtualPort>> GetPorts(PortsFamily family, CancellationToken cancellationToken = default)
    {
        var databaseAvailability = await _deviceDataGateway.CheckDatabaseAvailabilityAsync(cancellationToken);
        if (!databaseAvailability.IsConnectionAvailable)
            return [];

        var ports = await _deviceDataGateway.GetPortsAsync(cancellationToken)
            ?? throw new InvalidOperationException("The device-data gateway returned no port configuration.");

        return ports
            .Where(port => port is not null && !port.Family.Equals(family))
            .Select(port => _deviceFactory.GetPortDevice(port))
            .OfType<IVirtualPort>()
            .ToList();
    }

    public async Task Poll(
        IEnumerable<IVirtualPort> virtualPorts,
        DateTime? pollDate,
        Intervals interval = Intervals.Cycled,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var ports = virtualPorts?.ToList() ?? [];

            switch (interval)
            {
                case Intervals.Cycled:
                    await PollCycledAsync(ports, cancellationToken);
                    break;
                case Intervals.Timered:
                    await PollTimeredAsync(ports, pollDate, cancellationToken);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(interval), interval, "Unknown polling interval.");
            }
        }
        catch (OperationCanceledException exception) when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogDebug(exception, "Polling cancelled for interval {PollingInterval}", interval);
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
        IEnumerable<(int id, DateTime date)>? powerDates = energyDate is null
            ? await _deviceDataGateway.GetLastPowerDatesAsync(cancellationToken)
            : null;

        await PollPortsAsync(ports, energyDate, powerDates, cancellationToken);

        if (energyDate is not null)
        {
            var inquiryBatch = DevicePollingBatch.Create([
                DevicePollingResult.Create(DbCommandType.InsertInquiry, ("@date", energyDate.Value))
            ]);
            await _deviceDataGateway.SavePollingBatchAsync(inquiryBatch, cancellationToken);
        }
    }

    private async Task PollPortsAsync(
        IReadOnlyList<IVirtualPort> ports,
        DateTime? energyDate,
        IEnumerable<(int id, DateTime date)>? powerDates,
        CancellationToken cancellationToken)
    {
        using var throttler = new SemaphoreSlim(MaxDegreeOfParallelism);
        var pollTasks = ports.Select(async port =>
        {
            await throttler.WaitAsync(cancellationToken);
            try
            {
                var dates = powerDates is null
                    ? null
                    : powerDates.Where(pair => port.AccPoints?.Any(point => point.Id == pair.id) == true).ToList();
                await port.Poll(energyDate, dates, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Polling failed for virtual port {PortId}", port.Id);
                port.ChangeStatus(Status.Failed, $"Polling failed: {exception.Message}");
            }
            finally
            {
                throttler.Release();
            }
        });

        await Task.WhenAll(pollTasks);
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

            if (items is { Count: > 0 })
            {
                try
                {
                    await _deviceDataGateway.UpdatePointsAsync(items, cancellationToken);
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
}
