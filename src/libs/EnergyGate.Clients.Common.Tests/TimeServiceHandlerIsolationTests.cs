using System.Threading.Channels;
using EnergyGate.Clients.Common.Services;
using Microsoft.Extensions.Time.Testing;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class TimeServiceHandlerIsolationTests
{
    private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(10);

    [TestMethod]
    public async Task ThrowingSubscriber_DoesNotPreventOthers_AndNextScheduledTickRuns()
    {
        var clock = new ObservableClock(new DateTimeOffset(2026, 11, 27, 12, 10, 55, TimeSpan.Zero));
        var service = new TimeService(null, clock);
        var calls = Channel.CreateUnbounded<(string Handler, DateTime Time)>();
        service.OnTimeTriggered += (_, e) => { calls.Writer.TryWrite(("first", e.PollTime)); throw new InvalidOperationException("subscriber error"); };
        service.OnTimeTriggered += (_, e) => calls.Writer.TryWrite(("second", e.PollTime));
        try
        {
            await service.StartAsync().WaitAsync(Watchdog);
            await clock.WaitForTimer();
            clock.Fake.Advance(TimeSpan.FromSeconds(5));
            var first = new DateTime(2026, 11, 27, 12, 11, 0);
            Assert.AreEqual(("first", first), await calls.Reader.ReadAsync().AsTask().WaitAsync(Watchdog));
            Assert.AreEqual(("second", first), await calls.Reader.ReadAsync().AsTask().WaitAsync(Watchdog));
            await clock.WaitForTimer();

            clock.Fake.Advance(TimeSpan.FromMinutes(15));
            var second = new DateTime(2026, 11, 27, 12, 26, 0);
            Assert.AreEqual(("first", second), await calls.Reader.ReadAsync().AsTask().WaitAsync(Watchdog));
            Assert.AreEqual(("second", second), await calls.Reader.ReadAsync().AsTask().WaitAsync(Watchdog));
            await clock.WaitForTimer();
            Assert.IsFalse(calls.Reader.TryRead(out _));
        }
        finally
        {
            await service.StopAsync(default).WaitAsync(Watchdog);
        }
    }

    private sealed class ObservableClock : TimeProvider
    {
        private readonly Channel<bool> _registrations = Channel.CreateUnbounded<bool>();
        public FakeTimeProvider Fake { get; }
        public ObservableClock(DateTimeOffset start) { Fake = new FakeTimeProvider(start); Fake.SetLocalTimeZone(TimeZoneInfo.Utc); }
        public override DateTimeOffset GetUtcNow() => Fake.GetUtcNow();
        public override TimeZoneInfo LocalTimeZone => Fake.LocalTimeZone;
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = Fake.CreateTimer(callback, state, dueTime, period);
            _registrations.Writer.TryWrite(true);
            return timer;
        }
        public async Task WaitForTimer() => await _registrations.Reader.ReadAsync().AsTask().WaitAsync(Watchdog);
    }
}
