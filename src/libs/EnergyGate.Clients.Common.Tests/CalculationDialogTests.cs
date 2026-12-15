using EnergyGate.Clients.Common.ViewModels.Steampower.Dialogs;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Services;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class CalculationDialogTests
{
    [TestMethod]
    public async Task MissingArchive_AutomaticallyStartsEvenWithCachedSnapshot()
    {
        var calls = 0;
        var vm = new CalculationWorkflowViewModel("Test", SteampowerCalculationWorkflowService.StageNames,
            new(false, true, true), session =>
            {
                calls++;
                Assert.AreEqual(CalculationStructureChoice.CurrentTree, session.StructureChoice);
                Assert.IsFalse(session.ReplaceArchive);
                return Task.CompletedTask;
            }, new SynchronizationContext());
        Assert.IsFalse(vm.CanStart);
        await vm.RunWhenReadyAsync().WaitAsync(TimeSpan.FromSeconds(2));
        Assert.AreEqual(1, calls);
    }

    [TestMethod]
    public async Task ExistingArchive_StartsOnlyAfterChoiceAndClearsHiddenReplacement()
    {
        var vm = new CalculationWorkflowViewModel("Test", SteampowerCalculationWorkflowService.StageNames,
            new(true, false, false), async session =>
            {
                Assert.IsFalse(session.ReplaceArchive);
                Assert.IsFalse(await session.ConfirmAsync("Test", "Save?"));
            }, new SynchronizationContext());
        var completion = vm.RunWhenReadyAsync();
        Assert.IsFalse(vm.IsStarted);
        Assert.AreEqual(3, vm.StructureOptions.Count);
        Assert.AreEqual(CalculationStructureChoice.StoredArchive, vm.StructureChoice);
        Assert.IsFalse(vm.CanOfferReplacement);
        vm.SelectedStructureChoice = CalculationStructureChoice.CurrentTree;
        Assert.IsTrue(vm.CanOfferReplacement);
        vm.ReplaceArchive = true;
        vm.SelectedStructureChoice = CalculationStructureChoice.ArchivedTree;
        Assert.IsFalse(vm.CanOfferReplacement);
        Assert.IsFalse(vm.ReplaceArchive);
        vm.StartCommand.Execute(null);
        Assert.IsFalse(vm.CanStart);
        Assert.IsTrue(vm.IsBooleanConfirmation);
        vm.ConfirmNoCommand.Execute(null);
        await completion.WaitAsync(TimeSpan.FromSeconds(2));
    }
}
