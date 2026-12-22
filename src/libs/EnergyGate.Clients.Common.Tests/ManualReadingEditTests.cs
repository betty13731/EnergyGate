using EnergyGate.Clients.Common.Models.Steampower;
using EnergyGate.Clients.Common.ViewModels.Steampower;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class ManualReadingEditTests
{
    private static readonly ReportPeriod Period = new(new DateTime(2026, 12, 10), ArchivePeriod.FirstDecade);

    private static WorkspaceNodeViewModel Row(int id, DataType data) => new(new WorkspaceNodeModel
    {
        Id = id, Type = ObjectType.Point, Auto = "w", Data = data, Ap1 = 10, Ap2 = 15, Ap3 = 19, Klf = 2, Accounting = 10
    });

    [TestMethod]
    public void OnlyInputColumnsForTheRowTypeAreEditable()
    {
        var energy = Row(1, DataType.Energy);
        var power = Row(2, DataType.Power);
        Assert.IsTrue(energy.CanEditReading(nameof(energy.StartReading)));
        Assert.IsFalse(power.CanEditReading(nameof(power.StartReading)));
        Assert.IsTrue(energy.CanEditReading(nameof(energy.EndReading)));
        Assert.IsFalse(energy.CanEditReading(nameof(energy.Accounting)));
        Assert.IsTrue(power.CanEditReading(nameof(power.Accounting)));
        Assert.IsFalse(power.CanEditReading(nameof(power.EndReading)));
        var automatic = new WorkspaceNodeViewModel(new WorkspaceNodeModel { Auto = "r", Data = DataType.Energy });
        Assert.IsFalse(automatic.CanEditReading(nameof(automatic.StartReading)));
        Assert.IsFalse(automatic.CanEditReading(nameof(automatic.EndReading)));
    }

    [TestMethod]
    public async Task InvalidAndUnchangedValues_DoNotSendRequests()
    {
        var row = Row(1, DataType.Energy);
        await Assert.ThrowsExactlyAsync<FormatException>(() =>
            row.SaveReadingAsync(Period, "abc", _ => throw new AssertFailedException()));
        Assert.IsFalse(await row.SaveReadingAsync(Period, "15.0", _ => throw new AssertFailedException()));
        Assert.AreEqual(15d, row.EndReading);
    }

    [TestMethod]
    public async Task DifferentRows_ApplyOnlyTheirOwnConfirmedValues()
    {
        var energy = Row(263, DataType.Energy);
        var power = Row(276, DataType.Power);
        var pending = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var save = energy.SaveReadingAsync(Period, "17,25", request =>
        {
            Assert.AreEqual((263, new DateTime(2026, 12, 10, 23, 56, 0), 17.25, DataType.Energy),
                (request.NodeId, request.Date, request.Accounting, request.Data));
            return pending.Task;
        });
        Assert.IsTrue(energy.IsSavingReading);
        Assert.IsFalse(energy.CanEditReading(nameof(energy.EndReading)));
        Assert.AreEqual(15d, energy.EndReading);
        Assert.AreEqual(10d, energy.Accounting);
        await power.SaveReadingAsync(Period, "0", request =>
        {
            Assert.AreEqual((276, new DateTime(2026, 12, 1), 0d, DataType.Power),
                (request.NodeId, request.Date, request.Accounting, request.Data));
            return Task.FromResult(true);
        });
        Assert.AreEqual(0d, power.Accounting);
        Assert.AreEqual(19d, power.EndReading);
        pending.SetResult(true);
        await save;
        Assert.AreEqual(17.25, energy.EndReading);
        Assert.AreEqual(14.5, energy.Accounting);
        Assert.IsFalse(energy.IsSavingReading);
    }

    [TestMethod]
    [DataRow(DataType.Energy)]
    [DataRow(DataType.Power)]
    public async Task FailedOrUnconfirmedWrite_PreservesValues(DataType type)
    {
        var row = Row(1, type);
        var original = (row.EndReading, row.Accounting);
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            row.SaveReadingAsync(Period, "25", _ => Task.FromResult(false)));
        await Assert.ThrowsExactlyAsync<HttpRequestException>(() =>
            row.SaveReadingAsync(Period, "25", _ => throw new HttpRequestException()));
        Assert.AreEqual(original, (row.EndReading, row.Accounting));
        Assert.IsFalse(row.IsSavingReading);
    }

    [TestMethod]
    public async Task MonthlyEnergy_UsesLastDayOfYear()
    {
        var row = Row(1, DataType.Energy);
        await row.SaveReadingAsync(new ReportPeriod(new DateTime(2026, 12, 31), ArchivePeriod.Monthly), "16", request =>
        {
            Assert.AreEqual(new DateTime(2026, 12, 31, 23, 56, 0), request.Date);
            return Task.FromResult(true);
        });
    }

    [TestMethod]
    [DataRow(ArchivePeriod.FirstDecade, 10, 1)]
    [DataRow(ArchivePeriod.SecondDecade, 20, 11)]
    [DataRow(ArchivePeriod.Monthly, 31, 21)]
    public async Task ManualColumns_UseExactTimestamps(ArchivePeriod choice, int lastDay, int powerDay)
    {
        var period = new ReportPeriod(new DateTime(2024, 3, lastDay), choice);
        var energy = Row(1, DataType.Energy);
        var power = Row(2, DataType.Power);
        var dates = new List<DateTime>();
        Task<bool> Save(EnergyGate.Clients.Common.Messages.Steampower.SteampowerSaveInputRequest request)
        {
            dates.Add(request.Date);
            return Task.FromResult(true);
        }
        await energy.SaveReadingAsync(period, nameof(energy.StartReading), "12", Save);
        Assert.AreEqual((12d, 15d, 6d), (energy.StartReading, energy.EndReading, energy.Accounting));
        await energy.SaveReadingAsync(period, nameof(energy.EndReading), "20", Save);
        Assert.AreEqual((12d, 20d, 16d), (energy.StartReading, energy.EndReading, energy.Accounting));
        await power.SaveReadingAsync(period, nameof(power.Accounting), "21", Save);
        CollectionAssert.AreEqual(new[]
        {
            new DateTime(2024, 2, 29, 23, 56, 0),
            new DateTime(2024, 3, lastDay, 23, 56, 0),
            new DateTime(2024, 3, powerDay)
        }, dates);
    }
}
