using System.Threading.Channels;
using EnergyGate.Clients.Common.Services;
using Microsoft.Extensions.Time.Testing;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class TimeServiceFakeClockTests
{
    private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(10);
    private static readonly DateTimeOffset Start = new(2026, 11, 27, 12, 10, 55, TimeSpan.Zero);

    [TestMethod]
    public async Task DelayedTimer_DispatchesOnlyLatestMissedSlot_ThenResumesSchedule()
    {
        var clock = new ObservableClock(Start);
        var service = new TimeService(null, clock);
        var events = Channel.CreateUnbounded<DateTime>();
        service.OnTimeTriggered += (_, e) => events.Writer.TryWrite(e.PollTime);
        try
        {
            await service.StartAsync();
            await clock.WaitForTimer();
            clock.Fake.Advance(TimeSpan.FromMinutes(31)); // 12:41:55; 11, 26 and 41 are due.
            Assert.AreEqual(new DateTime(2026, 11, 27, 12, 41, 0), await events.Reader.ReadAsync().AsTask().WaitAsync(Watchdog));
            await clock.WaitForTimer();
            Assert.IsFalse(events.Reader.TryRead(out _), "Missed slots must not be replayed.");

            clock.Fake.Advance(TimeSpan.FromMinutes(14).Add(TimeSpan.FromSeconds(5)));
            Assert.AreEqual(new DateTime(2026, 11, 27, 12, 56, 0), await events.Reader.ReadAsync().AsTask().WaitAsync(Watchdog));
            await clock.WaitForTimer();
            Assert.IsFalse(events.Reader.TryRead(out _));
        }
        finally
        {
            await service.StopAsync(default).WaitAsync(Watchdog);
        }
    }

    [TestMethod]
    public async Task ClockMovesBackward_DoesNotRedispatchPreviousSlot_AndContinuesAtNextSlot()
    {
        var clock = new ObservableClock(Start);
        var service = new TimeService(null, clock);
        var events = Channel.CreateUnbounded<DateTime>();
        service.OnTimeTriggered += (_, e) => events.Writer.TryWrite(e.PollTime);
        try
        {
            await service.StartAsync();
            await clock.WaitForTimer();
            clock.Fake.Advance(TimeSpan.FromSeconds(5));
            Assert.AreEqual(new DateTime(2026, 11, 27, 12, 11, 0), await events.Reader.ReadAsync().AsTask().WaitAsync(Watchdog));
            await clock.WaitForTimer();

            clock.Fake.AdjustTime(new DateTimeOffset(2026, 11, 27, 12, 0, 0, TimeSpan.Zero));
            clock.Fake.Advance(TimeSpan.FromSeconds(5));
            await clock.WaitForTimer();
            Assert.IsFalse(events.Reader.TryRead(out _));
            clock.Fake.Advance(TimeSpan.FromMinutes(11)); // 12:11:05, the already dispatched slot.
            await clock.WaitForTimer();
            Assert.IsFalse(events.Reader.TryRead(out _), "A backwards clock change must not repeat the prior slot.");

            clock.Fake.Advance(TimeSpan.FromMinutes(14).Add(TimeSpan.FromSeconds(55)));
            Assert.AreEqual(new DateTime(2026, 11, 27, 12, 26, 0), await events.Reader.ReadAsync().AsTask().WaitAsync(Watchdog));
            await clock.WaitForTimer();
            Assert.IsFalse(events.Reader.TryRead(out _));
        }
        finally
        {
            await service.StopAsync(default).WaitAsync(Watchdog);
        }
    }

    // Observe timer registration, not elapsed real time, before moving the fake clock again.
    private sealed class ObservableClock : TimeProvider
    {
        private readonly Channel<bool> _timers = Channel.CreateUnbounded<bool>();
        public FakeTimeProvider Fake { get; }
        public ObservableClock(DateTimeOffset start)
        {
            Fake = new FakeTimeProvider(start);
            Fake.SetLocalTimeZone(TimeZoneInfo.Utc);
        }
        public override DateTimeOffset GetUtcNow() => Fake.GetUtcNow();
        public override TimeZoneInfo LocalTimeZone => Fake.LocalTimeZone;
        public override long GetTimestamp() => Fake.GetTimestamp();
        public override long TimestampFrequency => Fake.TimestampFrequency;
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = Fake.CreateTimer(callback, state, dueTime, period);
            _timers.Writer.TryWrite(true);
            return timer;
        }
        public async Task WaitForTimer() => await _timers.Reader.ReadAsync().AsTask().WaitAsync(Watchdog);
    }
}
