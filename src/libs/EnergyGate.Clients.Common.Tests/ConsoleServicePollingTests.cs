using System.Reflection;
using EnergyGate.Apps.Console.Client.Services;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Common.Enums;
using EnergyGate.DeviceFactory.Abstractions;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class ConsoleServicePollingTests
{
    private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(10);
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    [TestMethod]
    public async Task ParallelTicks_AreSkippedWhilePolling_AndStopWaitsForRelease()
    {
        var timer = new FakeTimer();
        var poll = new BlockingPoll();
        using var provider = new ServiceCollection().AddSingleton<IPollService>(poll).BuildServiceProvider();
        var service = new ConsoleService(provider.GetRequiredService<IServiceScopeFactory>(), timer);
        var type = typeof(ConsoleService);
        type.GetField("virtualPorts", PrivateInstance)!.SetValue(service, new List<IVirtualPort>());
        type.GetField("_timedPollingEnabled", PrivateInstance)!.SetValue(service, true);
        var start = type.GetMethod("StartTimedPoll", PrivateInstance)!;
        EventHandler<PollTimeArgs> callback = (_, args) => start.Invoke(service, [args, null]);
        type.GetField("_timedPollingHandler", PrivateInstance)!.SetValue(service, callback);
        timer.OnTimeTriggered += callback;
        Task? stopped = null;
        try
        {
            var firstTime = new DateTime(2026, 11, 27, 12, 41, 0);
            timer.Fire(firstTime);
            await poll.Started.Task.WaitAsync(Watchdog);
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var events = Enumerable.Range(0, 20).Select(async i =>
            {
                await gate.Task;
                timer.Fire(new DateTime(2026, 11, 27, 12, i % 2 == 0 ? 56 : 26, 0));
            }).ToArray();
            gate.TrySetResult();
            await Task.WhenAll(events).WaitAsync(Watchdog);
            Assert.AreEqual(1, poll.Count);
            Assert.AreEqual(firstTime, poll.PollTime);
            Assert.AreEqual(Intervals.Timered, poll.Interval);

            stopped = (Task)type.GetMethod("StopPollingAsync", PrivateInstance)!.Invoke(service, null)!;
            await timer.Stopped.Task.WaitAsync(Watchdog);
            Assert.IsTrue(poll.Token.IsCancellationRequested);
            Assert.IsFalse(stopped.IsCompleted, "Stop must wait for the in-flight poll.");
            Assert.AreEqual(0, timer.SubscriberCount);
            timer.Fire(firstTime.AddMinutes(30));
            Assert.AreEqual(1, poll.Count);
            poll.Release.TrySetResult();
            await stopped.WaitAsync(Watchdog);
            Assert.AreEqual(1, poll.Count, "Skipped events must not be queued after shutdown.");
        }
        finally
        {
            if (stopped is null)
                stopped = (Task)type.GetMethod("StopPollingAsync", PrivateInstance)!.Invoke(service, null)!;
            poll.Release.TrySetResult();
            await stopped.WaitAsync(Watchdog);
        }
    }

    private sealed class FakeTimer : ITimeService
    {
        public event EventHandler<PollTimeArgs>? OnTimeTriggered;
        public TaskCompletionSource Stopped { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int SubscriberCount => OnTimeTriggered?.GetInvocationList().Length ?? 0;
        public Task StartAsync(CancellationToken token) => Task.CompletedTask;
        public Task StopAsync(CancellationToken token) { Stopped.TrySetResult(); return Task.CompletedTask; }
        public void Fire(DateTime time) => OnTimeTriggered?.Invoke(this, new PollTimeArgs { PollTime = time });
    }

    private sealed class BlockingPoll : IPollService
    {
        private int _count;
        public int Count => Volatile.Read(ref _count);
        public DateTime? PollTime { get; private set; }
        public Intervals Interval { get; private set; }
        public CancellationToken Token { get; private set; }
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async Task Poll(IEnumerable<IVirtualPort> ports, DateTime? pollDate, Intervals interval = Intervals.Cycled, CancellationToken Cancel = default)
        {
            Interlocked.Increment(ref _count);
            PollTime = pollDate;
            Interval = interval;
            Token = Cancel;
            Started.TrySetResult();
            await Release.Task;
        }
        public Task<List<IVirtualPort>> GetPorts(PortsFamily family, CancellationToken Cancel = default) => throw new InvalidOperationException("Unexpected port discovery");
    }
}
