using System.Reflection;
using EnergyGate.Clients.Common.Services;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class TimeServiceTests
{
    private static DateTime Calculate(TimeService service, string method, DateTime input) =>
        (DateTime)typeof(TimeService).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(service, [input])!;

    [TestMethod]
    public void Schedule_UsesExpectedQuarterHourOffsets()
    {
        var intervals = (IReadOnlyList<TimeSpan>)typeof(TimeService)
            .GetField("PollIntervals", BindingFlags.NonPublic | BindingFlags.Static)!
            .GetValue(null)!;
        CollectionAssert.AreEqual(new[] { TimeSpan.FromMinutes(11), TimeSpan.FromMinutes(26), TimeSpan.FromMinutes(41), TimeSpan.FromMinutes(56) }, intervals.ToArray());
    }

    [TestMethod]
    public void NextPollTime_IsStrictlyAfterInput_AndWrapsToNextDay()
    {
        var service = new TimeService(null);
        var day = new DateTime(2026, 11, 27);
        var cases = new[]
        {
            (day.AddMinutes(10), day.AddMinutes(11)),
            (day.AddMinutes(11), day.AddMinutes(26)),
            (day.AddMinutes(25).AddSeconds(59), day.AddMinutes(26)),
            (day.AddMinutes(26), day.AddMinutes(41)),
            (day.AddMinutes(41), day.AddMinutes(56)),
            (day.AddHours(23).AddMinutes(56), day.AddDays(1).AddMinutes(11))
        };
        foreach (var (input, expected) in cases)
            Assert.AreEqual(expected, Calculate(service, "GetNextPollTime", input), $"Input: {input:O}");
    }

    [TestMethod]
    public void LatestPollTime_IncludesBoundary_AndWrapsToPreviousDay()
    {
        var service = new TimeService(null);
        var day = new DateTime(2026, 11, 27);
        var cases = new[]
        {
            (day, day.AddHours(-1).AddMinutes(56)),
            (day.AddMinutes(10).AddSeconds(59), day.AddHours(-1).AddMinutes(56)),
            (day.AddMinutes(11), day.AddMinutes(11)),
            (day.AddMinutes(26), day.AddMinutes(26)),
            (day.AddMinutes(41), day.AddMinutes(41)),
            (day.AddMinutes(59), day.AddMinutes(56))
        };
        foreach (var (input, expected) in cases)
            Assert.AreEqual(expected, Calculate(service, "GetLatestPollTime", input), $"Input: {input:O}");
    }

    [TestMethod]
    public async Task StartAndStop_AreIdempotent_AndRestartCreatesNewSchedule()
    {
        var service = new TimeService(null);
        var field = typeof(TimeService).GetField("_scheduleTask", BindingFlags.Instance | BindingFlags.NonPublic)!;
        try
        {
            await service.StopAsync(default);
            await service.StartAsync();
            var first = (Task)field.GetValue(service)!;
            Assert.IsFalse(first.IsCompleted);
            await service.StartAsync();
            Assert.AreSame(first, field.GetValue(service));
            await service.StopAsync(default);
            Assert.IsTrue(first.IsCompletedSuccessfully);
            Assert.IsNull(field.GetValue(service));
            await service.StopAsync(default);
            await service.StartAsync();
            var second = (Task)field.GetValue(service)!;
            Assert.AreNotSame(first, second);
            Assert.IsFalse(second.IsCompleted);
        }
        finally
        {
            await service.StopAsync(default);
        }
    }

}
