using System.Collections.Concurrent;
using System.Reflection;
using System.Threading.Channels;
using CommunityToolkit.Mvvm.Messaging;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Clients.Common.Services;
using EnergyGate.Common.Enums;
using EnergyGate.DeviceFactory.Abstractions;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
[DoNotParallelize]
public class DevicesProcessingConcurrencyTests
{
    private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(10);
    private static readonly BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;

    [TestMethod]
    public async Task ConcurrentTicks_IncludingEnergySlot_AreSkippedWithoutDeferredPolls()
    {
        using var fixture = new Fixture();
        using var cancellation = new CancellationTokenSource();
        var work = fixture.Service.DoWorkAsync(cancellation.Token);
        try
        {
            await fixture.Ready();
            fixture.Timer.Fire(new DateTime(2026, 11, 27, 12, 41, 0));
            var first = await fixture.Poll.NextTimed();
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var events = Enumerable.Range(0, 20).Select(async i =>
            {
                await gate.Task;
                fixture.Timer.Fire(new DateTime(2026, 11, 27, 12, i % 2 == 0 ? 56 : 26, 0));
            }).ToArray();
            gate.SetResult();
            await Task.WhenAll(events).WaitAsync(Watchdog);
            Assert.AreEqual(1, fixture.Poll.TimedCount);
            Assert.AreEqual(new DateTime(2026, 11, 27, 12, 41, 0), first.Time);

            var completedPoll = fixture.ActiveTimedTask;
            first.Release.TrySetResult();
            await completedPoll.WaitAsync(Watchdog);
            Assert.AreEqual(1, fixture.Poll.TimedCount, "Skipped callbacks must not be queued after the active poll finishes.");
            Assert.IsFalse(fixture.Poll.HasQueuedTimedCall());

            fixture.Timer.Fire(new DateTime(2026, 11, 27, 13, 11, 0));
            var next = await fixture.Poll.NextTimed();
            Assert.AreEqual(new DateTime(2026, 11, 27, 13, 11, 0), next.Time);
            Assert.AreEqual(2, fixture.Poll.TimedCount);
            var nextTask = fixture.ActiveTimedTask;
            next.Release.TrySetResult();
            await nextTask.WaitAsync(Watchdog);
            Assert.IsFalse(fixture.Poll.HasQueuedTimedCall());
        }
        finally
        {
            fixture.Poll.ReleaseAll();
            cancellation.Cancel();
            await work.WaitAsync(Watchdog);
        }
    }

    [TestMethod]
    public async Task OldCallback_AfterModeRestart_DoesNotStartPoll_ButCurrentCallbackDoes()
    {
        using var fixture = new Fixture();
        using var cancellation = new CancellationTokenSource();
        var work = fixture.Service.DoWorkAsync(cancellation.Token);
        var observer = new object();
        var waiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            await fixture.Ready();
            var old = fixture.Timer.CopyCallback();
            WeakReferenceMessenger.Default.Register<ServiceStatusItemMessage>(observer, (_, message) =>
            {
                if (message.Item.PollType == PollMode.None && message.Item.ServiceStatus == Status.Waited)
                    waiting.TrySetResult();
            });
            WeakReferenceMessenger.Default.Send(new ChangePollModeMessage(PollMode.None));
            await waiting.Task.WaitAsync(Watchdog);
            WeakReferenceMessenger.Default.Send(new ChangePollModeMessage(PollMode.All));
            await fixture.Ready();
            var current = fixture.Timer.CopyCallback();
            Assert.AreNotSame(old, current);
            old(fixture.Timer, new PollTimeArgs { PollTime = new DateTime(2026, 11, 27, 12, 56, 0) });
            Assert.AreEqual(0, fixture.Poll.TimedCount);
            Assert.IsFalse(fixture.Poll.HasQueuedTimedCall());

            current(fixture.Timer, new PollTimeArgs { PollTime = new DateTime(2026, 11, 27, 13, 11, 0) });
            var poll = await fixture.Poll.NextTimed();
            Assert.AreEqual(new DateTime(2026, 11, 27, 13, 11, 0), poll.Time);
            Assert.AreEqual(1, fixture.Poll.TimedCount);
            var pollTask = fixture.ActiveTimedTask;
            poll.Release.TrySetResult();
            await pollTask.WaitAsync(Watchdog);
            Assert.IsFalse(fixture.Poll.HasQueuedTimedCall());
        }
        finally
        {
            WeakReferenceMessenger.Default.UnregisterAll(observer);
            fixture.Poll.ReleaseAll();
            cancellation.Cancel();
            await work.WaitAsync(Watchdog);
        }
    }

    [TestMethod]
    public async Task TimerStopThrows_ModeCanRestartAndPollAgain()
    {
        using var fixture = new Fixture();
        fixture.Timer.FailStop = true;
        using var cancellation = new CancellationTokenSource();
        var work = fixture.Service.DoWorkAsync(cancellation.Token);
        var observer = new object();
        var waiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            await fixture.Ready();
            WeakReferenceMessenger.Default.Register<ServiceStatusItemMessage>(observer, (_, message) =>
            {
                if (message.Item.PollType == PollMode.None && message.Item.ServiceStatus == Status.Waited)
                    waiting.TrySetResult();
            });
            WeakReferenceMessenger.Default.Send(new ChangePollModeMessage(PollMode.None));
            await waiting.Task.WaitAsync(Watchdog);
            Assert.AreEqual(1, fixture.Timer.StopCalls);
            Assert.AreEqual(0, fixture.Timer.SubscriberCount);
            WeakReferenceMessenger.Default.Send(new ChangePollModeMessage(PollMode.All));
            await fixture.Ready();
            fixture.Timer.Fire(new DateTime(2026, 11, 27, 12, 56, 0));
            var poll = await fixture.Poll.NextTimed();
            Assert.AreEqual(new DateTime(2026, 11, 27, 12, 56, 0), poll.Time);
            var active = fixture.ActiveTimedTask;
            poll.Release.TrySetResult();
            await active.WaitAsync(Watchdog);
            Assert.AreEqual(1, fixture.Poll.TimedCount);
        }
        finally
        {
            WeakReferenceMessenger.Default.UnregisterAll(observer);
            fixture.Poll.ReleaseAll();
            cancellation.Cancel();
            await work.WaitAsync(Watchdog);
        }
    }

    private sealed class Fixture : IDisposable
    {
        private readonly ServiceProvider _provider;
        public TimerFake Timer { get; } = new();
        public PollFake Poll { get; } = new();
        public DevicesProcessingService Service { get; }
        public Task ActiveTimedTask => ((NonQueuingTaskGate)typeof(DevicesProcessingService).GetField("_timedPollGate", PrivateInstance)!.GetValue(Service)!).ActiveTask;
        public Fixture()
        {
            _provider = new ServiceCollection().AddSingleton<IPollService>(Poll).BuildServiceProvider();
            Service = new DevicesProcessingService(_provider.GetRequiredService<IServiceScopeFactory>(), Timer, null!, null);
            typeof(DevicesProcessingService).GetField("_virtualPorts", PrivateInstance)!.SetValue(Service, new List<IVirtualPort>());
            typeof(DevicesProcessingService).GetProperty(nameof(DevicesProcessingService.PollType))!.SetValue(Service, PollMode.All);
        }
        public async Task Ready()
        {
            await Timer.Starts.Reader.ReadAsync().AsTask().WaitAsync(Watchdog);
            await Poll.CycledStarts.Reader.ReadAsync().AsTask().WaitAsync(Watchdog);
        }
        public void Dispose() { WeakReferenceMessenger.Default.UnregisterAll(Service); _provider.Dispose(); }
    }

    private sealed class TimerFake : ITimeService
    {
        public event EventHandler<PollTimeArgs>? OnTimeTriggered;
        public Channel<bool> Starts { get; } = Channel.CreateUnbounded<bool>();
        public bool FailStop { get; set; }
        public int StopCalls { get; private set; }
        public int SubscriberCount => OnTimeTriggered?.GetInvocationList().Length ?? 0;
        public Task StartAsync(CancellationToken token) { Starts.Writer.TryWrite(true); return Task.CompletedTask; }
        public Task StopAsync(CancellationToken token)
        {
            StopCalls++;
            return FailStop ? Task.FromException(new InvalidOperationException("timer stop failed")) : Task.CompletedTask;
        }
        public EventHandler<PollTimeArgs> CopyCallback() => OnTimeTriggered ?? throw new InvalidOperationException("Timer not subscribed.");
        public void Fire(DateTime time) => OnTimeTriggered?.Invoke(this, new PollTimeArgs { PollTime = time });
    }

    private sealed class PollCall(DateTime? time)
    {
        public DateTime? Time { get; } = time;
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private sealed class PollFake : IPollService
    {
        private readonly ConcurrentBag<PollCall> _all = new();
        private readonly Channel<PollCall> _timed = Channel.CreateUnbounded<PollCall>();
        private int _count;
        public Channel<bool> CycledStarts { get; } = Channel.CreateUnbounded<bool>();
        public int TimedCount => Volatile.Read(ref _count);
        public async Task<PollCall> NextTimed() => await _timed.Reader.ReadAsync().AsTask().WaitAsync(Watchdog);
        public bool HasQueuedTimedCall() => _timed.Reader.TryRead(out _);
        public void ReleaseAll() { foreach (var call in _all) call.Release.TrySetResult(); }
        public async Task Poll(IEnumerable<IVirtualPort> ports, DateTime? date, Intervals interval = Intervals.Cycled, CancellationToken Cancel = default)
        {
            if (interval == Intervals.Cycled)
            {
                CycledStarts.Writer.TryWrite(true);
                await Task.Delay(System.Threading.Timeout.Infinite, Cancel);
                return;
            }
            var call = new PollCall(date);
            _all.Add(call);
            Interlocked.Increment(ref _count);
            _timed.Writer.TryWrite(call);
            await call.Release.Task;
        }
        public Task<List<IVirtualPort>> GetPorts(PortsFamily family, CancellationToken Cancel = default) => throw new InvalidOperationException("Unexpected port discovery");
    }
}
