using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Services;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class ReportPeriodTests
{
    [TestMethod]
    [DataRow(10, 2025, 12, 31, ArchivePeriod.Monthly)]
    [DataRow(11, 2026, 1, 10, ArchivePeriod.FirstDecade)]
    [DataRow(15, 2026, 1, 10, ArchivePeriod.FirstDecade)]
    [DataRow(20, 2026, 1, 10, ArchivePeriod.FirstDecade)]
    [DataRow(21, 2026, 1, 20, ArchivePeriod.SecondDecade)]
    public void Resolve_UsesLastCompletedPeriod(int day, int year, int month, int end, ArchivePeriod choice)
    {
        var today = new DateTime(2026, 1, day);
        var expected = new ReportPeriod(new DateTime(year, month, end), choice);
        Assert.AreEqual(expected, ReportPeriod.Current(today));
        Assert.IsTrue(expected.IsCompleted(today));
        Assert.AreEqual(day > 20, new ReportPeriod(new DateTime(2026, 1, 20), ArchivePeriod.SecondDecade).IsCompleted(today));
        Assert.IsFalse(new ReportPeriod(today, ArchivePeriod.Monthly).IsCompleted(today));
        Assert.AreEqual(expected, ReportPeriod.Resolve(today, ArchivePeriod.SecondDecade, today));
        Assert.AreEqual(expected, ReportPeriod.Resolve(today, ArchivePeriod.Monthly, today));
    }

    [TestMethod]
    public async Task Workflow_RejectsFutureMonthBeforeAccessingData()
    {
        var workflow = new SteampowerCalculationWorkflowService(null!, null!, null!);
        var period = new ReportPeriod(new DateTime(DateTime.Today.Year + 1, 1, 20), ArchivePeriod.SecondDecade);
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => workflow.PrecheckPeriodAsync(period));
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => workflow.StartOperationAsync(period, null, false));
    }
}
