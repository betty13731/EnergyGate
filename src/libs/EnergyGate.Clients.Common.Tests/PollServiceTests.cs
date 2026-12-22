using EnergyGate.Common.Abstractions;
using EnergyGate.Common.Contracts.DevicePolling;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.DeviceFactory.Abstractions;
using EnergyGate.DeviceFactory.Abstractions.Base;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using EnergyGate.DeviceFactory.Implementation.Factory;
using EnergyGate.DeviceFactory.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class PollServiceTests
{
    private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(10);

    [TestMethod]
    public async Task TimeredPoll_PortFailureDoesNotPreventOtherPortResultsFromBeingSaved()
    {
        var gateway = new RecordingGateway();
        var updatedPoint = new FakeAccPointDevice(new AccPointDto { Id = 42, Name = "Updated point" });
        var failedPort = new FakeVirtualPort(1, [], _ =>
            Task.FromException<Status>(new InvalidOperationException("Port failure")));
        var successfulPort = new FakeVirtualPort(2, [updatedPoint], _ =>
        {
            updatedPoint.IsUpdated = true;
            return Task.FromResult(Status.Success);
        });
        var service = CreateService(gateway);

        await service.Poll([failedPort, successfulPort], null, Intervals.Timered);

        Assert.AreEqual(1, failedPort.PollCount);
        Assert.AreEqual(Status.Failed, failedPort.GetStatus());
        Assert.AreEqual(1, successfulPort.PollCount);
        Assert.AreEqual(1, gateway.UpdatedPoints.Count);
        Assert.AreSame(updatedPoint.AccPointDto, gateway.UpdatedPoints[0]);
    }

    [TestMethod]
    public async Task CycledPoll_CancellationIsPropagatedToPortAndCaller()
    {
        var gateway = new RecordingGateway();
        var pollStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var port = new FakeVirtualPort(1, [], async cancellationToken =>
        {
            pollStarted.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return Status.Success;
        });
        var service = CreateService(gateway);
        using var cancellation = new CancellationTokenSource();

        var polling = service.Poll([port], null, Intervals.Cycled, cancellation.Token);
        await pollStarted.Task.WaitAsync(Watchdog);
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() => polling);
        Assert.AreEqual(1, port.PollCount);
        Assert.AreEqual(0, gateway.UpdatedPoints.Count);
    }

    [TestMethod]
    public async Task TimeredPoll_EmptyPortListCompletesWithoutWritingResults()
    {
        var gateway = new RecordingGateway();
        var service = CreateService(gateway);

        await service.Poll(Array.Empty<IVirtualPort>(), null, Intervals.Timered);

        Assert.AreEqual(0, gateway.UpdatedPoints.Count);
        Assert.AreEqual(0, gateway.SavedBatches.Count);
    }

    [TestMethod]
    public async Task TimeredPoll_EnergySlotPassesEnergyDateAndSavesInquiry()
    {
        var gateway = new RecordingGateway();
        var energyDate = new DateTime(2026, 12, 4, 12, (int)TimerPolling.Energy, 0);
        var port = new FakeVirtualPort(1, [], _ => Task.FromResult(Status.Success));
        var service = CreateService(gateway);

        await service.Poll([port], energyDate, Intervals.Timered);

        Assert.AreEqual(energyDate, port.LastEnergyDate);
        Assert.IsNull(port.LastPowerDates);
        Assert.AreEqual(0, gateway.PowerDateQueryCount);
        var savedResult = gateway.SavedBatches.Single().Results.Single();
        Assert.AreEqual(DbCommandType.InsertInquiry, savedResult.CommandType);
        Assert.AreEqual(energyDate, savedResult.Parameters.GetProperty("@date").GetDateTime());
    }

    [TestMethod]
    public async Task TimeredPoll_PowerSlotPassesOnlyDatesForPointsOnPort()
    {
        var gateway = new RecordingGateway();
        var point = new FakeAccPointDevice(new AccPointDto { Id = 42, Name = "Power point" });
        var expectedDate = new DateTime(2026, 12, 4, 11, 0, 0);
        var powerPollTime = new DateTime(2026, 12, 4, 11, (int)TimerPolling.PowerFirst, 0);
        gateway.PowerDates =
        [
            (point.Id, expectedDate),
            (99, expectedDate.AddHours(-1))
        ];
        var port = new FakeVirtualPort(1, [point], _ => Task.FromResult(Status.Success));
        var service = CreateService(gateway);

        await service.Poll([port], powerPollTime, Intervals.Timered);

        Assert.IsNull(port.LastEnergyDate);
        Assert.AreEqual(1, gateway.PowerDateQueryCount);
        Assert.AreEqual((point.Id, expectedDate), port.LastPowerDates!.Single());
        Assert.AreEqual(0, gateway.SavedBatches.Count);
    }

    private static PollService CreateService(RecordingGateway gateway)
    {
        var factory = new EnergyDeviceFactory(new ConnectFactory(), new AccPointFactory(null), gateway);
        return new PollService(gateway, factory, NullLogger<PollService>.Instance);
    }

    private sealed class RecordingGateway : IPollingDataGateway
    {
        public List<AccPointDto> UpdatedPoints { get; } = [];
        public List<DevicePollingBatch> SavedBatches { get; } = [];
        public IEnumerable<(int Id, DateTime Date)> PowerDates { get; set; } = Array.Empty<(int Id, DateTime Date)>();
        public int PowerDateQueryCount { get; private set; }

        public Task<IEnumerable<VirtualPortDto>?> GetPortsAsync(CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Unexpected port discovery");

        public Task<IEnumerable<(int Id, DateTime Date)>> GetLastPowerDatesAsync(CancellationToken cancellationToken = default)
        {
            PowerDateQueryCount++;
            return Task.FromResult(PowerDates);
        }

        public Task UpdatePointsAsync(IEnumerable<AccPointDto>? points, CancellationToken cancellationToken = default)
        {
            if (points is not null)
                UpdatedPoints.AddRange(points);

            return Task.CompletedTask;
        }

        public Task<DevicePollingBatchAcknowledgement> SavePollingBatchAsync(
            DevicePollingBatch batch,
            CancellationToken cancellationToken = default)
        {
            SavedBatches.Add(batch);
            return Task.FromResult(new DevicePollingBatchAcknowledgement(batch.BatchId, true, batch.Results.Count));
        }
    }

    private sealed class FakeAccPointDevice(AccPointDto point) : AccPointDevice(point);

    private sealed class FakeVirtualPort(
        int id,
        IEnumerable<IAccPointDevice> points,
        Func<CancellationToken, Task<Status>> poll) : IVirtualPort
    {
        private readonly ObjectStatus _unitStatus = new();

        public event EventHandler<DeviceStatusChangedEventArgs>? StatusChanged;
        public Unit Unit => Unit.Port;
        public int Id => id;
        public ObjectStatus UnitStatus => _unitStatus;
        public Status IsPoll => Status.Unknown;
        public PortsFamily Family => default;
        public Intervals ReqInterval => default;
        public IVirtualPortConnect Connect => null!;
        public IEnumerable<IAccPointDevice>? AccPoints { get; private set; } = points.ToList();
        public int PollCount { get; private set; }
        public DateTime? LastEnergyDate { get; private set; }
        public IReadOnlyList<(int Id, DateTime Date)>? LastPowerDates { get; private set; }

        public Task<Status> Poll(DateTime? energyDate, IEnumerable<(int, DateTime)>? powerDates, CancellationToken Cancel = default)
        {
            PollCount++;
            LastEnergyDate = energyDate;
            LastPowerDates = powerDates?.ToList();
            return poll(Cancel);
        }

        public void AddPoints(IEnumerable<IAccPointDevice>? range) => AccPoints = range?.ToList();

        public void ChangeStatus(ObjectStatus? status)
        {
            _unitStatus.Change(status);
            StatusChanged?.Invoke(this, new());
        }

        public void ChangeStatus(Status? status, string? message)
        {
            _unitStatus.Change(status, message);
            StatusChanged?.Invoke(this, new());
        }

        public Status GetStatus() => _unitStatus.ObjStatus;
        public override string ToString() => $"Port {Id}";
    }
}