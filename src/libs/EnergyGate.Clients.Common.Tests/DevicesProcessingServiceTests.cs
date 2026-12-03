using System.Reflection;
using CommunityToolkit.Mvvm.Messaging;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Clients.Common.Services;
using EnergyGate.Common.Abstractions;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.DeviceFactory.Abstractions;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
[DoNotParallelize]
public class DevicesProcessingServiceTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private static readonly BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    [TestMethod]
    public async Task Stop_WaitsForInFlightPoll_SkipsOverlappingTicks_AndUnsubscribes()
    {
        using var fixture = new Fixture();
        using var stop = new CancellationTokenSource();
        Task work = fixture.Start(stop.Token);
        try
        {
            await fixture.Ready();
            var scheduled = new DateTime(2026, 11, 27, 12, 11, 0);
            fixture.Timer.Trigger(scheduled);
            await fixture.Poll.TimedStarted.Task.WaitAsync(Timeout);
            fixture.Timer.Trigger(scheduled.AddMinutes(15));
            Assert.AreEqual(1, fixture.Poll.TimedCalls);
            Assert.AreEqual(scheduled, fixture.Poll.ScheduledTime);
            Assert.AreEqual(Intervals.Timered, fixture.Poll.ScheduledInterval);
            Assert.AreEqual(0, fixture.Poll.ScheduledPortCount);

            stop.Cancel();
            await fixture.Timer.Stopped.Task.WaitAsync(Timeout);
            Assert.IsFalse(work.IsCompleted, "Shutdown must await the in-flight timed poll.");
            Assert.IsTrue(fixture.Poll.ScheduledToken.IsCancellationRequested);
            fixture.Timer.Trigger(scheduled.AddMinutes(30));
            Assert.AreEqual(1, fixture.Poll.TimedCalls);
            fixture.Poll.Release.TrySetResult();
            await work.WaitAsync(Timeout);
            Assert.AreEqual(Status.Stopped, fixture.Service.StatusAMR);
            Assert.AreEqual(0, fixture.Timer.SubscriberCount);
        }
        finally
        {
            fixture.Poll.Release.TrySetResult();
            stop.Cancel();
            await work.WaitAsync(Timeout);
        }
    }

    [TestMethod]
    public async Task DoWorkAsync_RejectsASecondConcurrentInvocation()
    {
        using var fixture = new Fixture();
        using var stop = new CancellationTokenSource();
        var work = fixture.Start(stop.Token);
        try
        {
            await fixture.Ready();
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => fixture.Start(stop.Token));
            Assert.AreEqual(1, fixture.Timer.StartCalls);
        }
        finally
        {
            stop.Cancel();
            await work.WaitAsync(Timeout);
        }
    }

    [TestMethod]
    public async Task ModeChange_WaitsForInFlightPoll_BeforeResettingCancellation()
    {
        using var fixture = new Fixture();
        using var stop = new CancellationTokenSource();
        Task work = fixture.Start(stop.Token);
        var reset = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var observer = new object();
        try
        {
            await fixture.Ready();
            fixture.Timer.Trigger(new DateTime(2026, 11, 27, 12, 11, 0));
            await fixture.Poll.TimedStarted.Task.WaitAsync(Timeout);
            var original = fixture.LinkedCancellation;
            WeakReferenceMessenger.Default.Register<ServiceStatusItemMessage>(observer, (_, _) =>
            {
                if (fixture.Timer.Stopped.Task.IsCompleted && fixture.LinkedCancellation is { } current && !ReferenceEquals(current, original))
                    reset.TrySetResult();
            });

            WeakReferenceMessenger.Default.Send(new ChangePollModeMessage(PollMode.None));
            await fixture.Timer.Stopped.Task.WaitAsync(Timeout);
            Assert.AreEqual(PollMode.None, fixture.Service.PollType);
            Assert.AreSame(original, fixture.LinkedCancellation);
            Assert.IsTrue(original!.IsCancellationRequested);
            Assert.IsFalse(reset.Task.IsCompleted, "Reset must wait for the in-flight timed poll.");
            Assert.AreEqual(0, fixture.Timer.SubscriberCount);

            fixture.Poll.Release.TrySetResult();
            await reset.Task.WaitAsync(Timeout);
            Assert.AreNotSame(original, fixture.LinkedCancellation);
            Assert.AreEqual(1, fixture.Poll.TimedCalls);
        }
        finally
        {
            WeakReferenceMessenger.Default.UnregisterAll(observer);
            fixture.Poll.Release.TrySetResult();
            stop.Cancel();
            await work.WaitAsync(Timeout);
        }
    }

    [TestMethod]
    public async Task DoWorkAsync_AfterInitializationFailureWaitsForManualPortLoad()
    {
        using var stop = new CancellationTokenSource();
        var poll = new FakePoll { ReturnNoPorts = true };
        using var provider = new ServiceCollection()
            .AddSingleton<IPollService>(poll)
            .BuildServiceProvider();
        var gateway = new SequentialDataGateway();
        var service = new DevicesProcessingService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            new FakeTimer(),
            gateway,
            null);
        var forceLoadAvailable = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var observer = new object();
        WeakReferenceMessenger.Default.Register<ServiceStatusItemMessage>(observer, (_, message) =>
        {
            if (message.Item.CanForceLoadPorts)
                forceLoadAvailable.TrySetResult();
        });

        Task work = service.DoWorkAsync(stop.Token);
        try
        {
            await forceLoadAvailable.Task.WaitAsync(Timeout);
            Assert.AreEqual(1, gateway.CheckCount);

            WeakReferenceMessenger.Default.Send(new ForceLoadPortsMessage());
            await poll.GetPortsStarted.Task.WaitAsync(Timeout);
            Assert.AreEqual(2, gateway.CheckCount);
            Assert.AreEqual(1, poll.GetPortsCalls);
        }
        finally
        {
            stop.Cancel();
            try
            {
                await work.WaitAsync(Timeout);
            }
            finally
            {
                WeakReferenceMessenger.Default.UnregisterAll(service);
                WeakReferenceMessenger.Default.UnregisterAll(observer);
            }
        }
    }

    [TestMethod]
    public async Task DoWorkAsync_ModeChangeDuringPortInitialization_IsRejected()
    {
        using var stop = new CancellationTokenSource();
        var poll = new FakePoll { CancelFirstGetPorts = true, ReturnNoPorts = true };
        using var provider = new ServiceCollection()
            .AddSingleton<IPollService>(poll)
            .BuildServiceProvider();
        var gateway = new SequentialDataGateway(firstCheckFails: false);
        var service = new DevicesProcessingService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            new FakeTimer(),
            gateway,
            null);
        Task work = service.DoWorkAsync(stop.Token);
        try
        {
            await poll.FirstGetPortsStarted.Task.WaitAsync(Timeout);
            WeakReferenceMessenger.Default.Send(new ChangePollModeMessage(PollMode.All));

            Assert.AreEqual(PollMode.None, service.PollType);
            Assert.IsFalse(poll.FirstGetPortsToken.IsCancellationRequested);
            Assert.AreEqual(1, gateway.CheckCount);
            Assert.AreEqual(1, poll.GetPortsCalls);
        }
        finally
        {
            stop.Cancel();
            await work.WaitAsync(Timeout);
            WeakReferenceMessenger.Default.UnregisterAll(service);
        }
    }

    private sealed class SequentialDataGateway : IDataGateway
    {
        private readonly bool _firstCheckFails;
        private int _checkCount;

        public SequentialDataGateway(bool firstCheckFails = true) => _firstCheckFails = firstCheckFails;

        public int CheckCount => Volatile.Read(ref _checkCount);
        public IDeviceDataGateway DeviceData => throw new NotSupportedException();
        public ISteampowerBusinessService Steampower => throw new NotSupportedException();
        public IVirtualPortService VirtualPorts => throw new NotSupportedException();
        public ITreeSchemaCrudService TreeSchema => throw new NotSupportedException();

        public Task<IReadOnlyList<DatabaseAvailabilityDto>> CheckDatabaseAvailabilityAsync(
            DatabaseAvailabilityScope scope,
            CancellationToken cancellationToken = default)
        {
            var checkCount = Interlocked.Increment(ref _checkCount);
            var isUnavailable = _firstCheckFails && checkCount == 1;

            IReadOnlyList<DatabaseAvailabilityDto> result =
            [
                new DatabaseAvailabilityDto
                {
                    Name = "Основная БД",
                    ConnectionStatus = new ObjectStatus
                    {
                        ObjStatus = isUnavailable ? Status.Failed : Status.Success,
                        Message = isUnavailable ? "Недоступна" : "Подключение установлено"
                    }
                }
            ];
            return Task.FromResult(result);
        }
    }

    private sealed class Fixture : IDisposable
    {
        private readonly ServiceProvider _provider;
        public FakeTimer Timer { get; } = new();
        public FakePoll Poll { get; } = new();
        public DevicesProcessingService Service { get; }
        public CancellationTokenSource? LinkedCancellation => (CancellationTokenSource?)typeof(DevicesProcessingService).GetField("_linkedCts", PrivateInstance)!.GetValue(Service);

        public Fixture()
        {
            _provider = new ServiceCollection().AddSingleton<IPollService>(Poll).BuildServiceProvider();
            Service = new DevicesProcessingService(_provider.GetRequiredService<IServiceScopeFactory>(), Timer, null!, null);
            // Avoid database and device I/O while exercising the real lifecycle and poll dispatch.
            typeof(DevicesProcessingService).GetField("_virtualPorts", PrivateInstance)!.SetValue(Service, new List<IVirtualPort>());
            typeof(DevicesProcessingService).GetProperty(nameof(DevicesProcessingService.PollType))!.SetValue(Service, PollMode.All);
        }

        public Task Start(CancellationToken token) => Service.DoWorkAsync(token);
        public async Task Ready()
        {
            await Timer.Started.Task.WaitAsync(Timeout);
            await Poll.CycledStarted.Task.WaitAsync(Timeout);
        }
        public void Dispose()
        {
            WeakReferenceMessenger.Default.UnregisterAll(Service);
            _provider.Dispose();
        }
    }

    private sealed class FakeTimer : ITimeService
    {
        public event EventHandler<PollTimeArgs>? OnTimeTriggered;
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Stopped { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int StartCalls { get; private set; }
        public int SubscriberCount => OnTimeTriggered?.GetInvocationList().Length ?? 0;
        public Task StartAsync(CancellationToken cancellationToken) { StartCalls++; Started.TrySetResult(); return Task.CompletedTask; }
        public Task StopAsync(CancellationToken cancellationToken) { Stopped.TrySetResult(); return Task.CompletedTask; }
        public void Trigger(DateTime time) => OnTimeTriggered?.Invoke(this, new PollTimeArgs { PollTime = time });
    }

    private sealed class FakePoll : IPollService
    {
        public TaskCompletionSource CycledStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource TimedStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource GetPortsStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource FirstGetPortsStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool CancelFirstGetPorts { get; init; }
        public bool ReturnNoPorts { get; init; }
        private int _getPortsCalls;
        public int GetPortsCalls => Volatile.Read(ref _getPortsCalls);
        public CancellationToken FirstGetPortsToken { get; private set; }
        public int TimedCalls { get; private set; }
        public DateTime? ScheduledTime { get; private set; }
        public Intervals ScheduledInterval { get; private set; }
        public int ScheduledPortCount { get; private set; }
        public CancellationToken ScheduledToken { get; private set; }

        public async Task Poll(IEnumerable<IVirtualPort> ports, DateTime? date, Intervals interval = Intervals.Cycled, CancellationToken Cancel = default)
        {
            if (interval == Intervals.Cycled)
            {
                CycledStarted.TrySetResult();
                await Task.Delay(System.Threading.Timeout.Infinite, Cancel);
                return;
            }
            TimedCalls++;
            ScheduledTime = date;
            ScheduledInterval = interval;
            ScheduledPortCount = ports.Count();
            ScheduledToken = Cancel;
            TimedStarted.TrySetResult();
            // Simulate a non-cooperative long operation; the service must still await it.
            await Release.Task;
        }
        public async Task<List<IVirtualPort>> GetPorts(PortsFamily family, CancellationToken Cancel = default)
        {
            var call = Interlocked.Increment(ref _getPortsCalls);
            if (call == 1)
            {
                FirstGetPortsToken = Cancel;
                FirstGetPortsStarted.TrySetResult();
                if (CancelFirstGetPorts)
                    await Task.Delay(System.Threading.Timeout.Infinite, Cancel);
            }

            GetPortsStarted.TrySetResult();
            if (!ReturnNoPorts)
                throw new InvalidOperationException("Port discovery is not part of this test.");

            return new List<IVirtualPort>();
        }
    }
}
