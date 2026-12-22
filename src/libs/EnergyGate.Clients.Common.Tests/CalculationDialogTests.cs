using EnergyGate.Clients.Common.ViewModels.Steampower.Dialogs;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Services;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class CalculationDialogTests
{
    [TestMethod]
    public async Task Confirmation_ImmediateDeclineCompletesPendingRequest()
    {
        var vm = new CalculationWorkflowViewModel("Test", SteampowerCalculationWorkflowService.StageNames,
            new(false, false, false), _ => Task.CompletedTask, new SynchronizationContext());
        vm.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(vm.IsConfirming) && vm.IsConfirming)
                vm.ConfirmNoCommand.Execute(null);
        };

        Assert.IsFalse(await vm.ConfirmAsync("Архив", "Сохранить?").WaitAsync(TimeSpan.FromSeconds(2)));
        Assert.IsFalse(vm.IsConfirming);
    }

    [TestMethod]
    public async Task MissingArchive_AutomaticallyStartsEvenWithCachedSnapshot()
    {
        var calls = 0;
        var vm = new CalculationWorkflowViewModel("Test", SteampowerCalculationWorkflowService.StageNames,
            new(false, true, true), session =>
            {
                calls++;
                Assert.AreEqual(CalculationStructureChoice.CurrentTree, session.StructureChoice);
                return Task.CompletedTask;
            }, new SynchronizationContext());
        Assert.IsFalse(vm.CanStart);
        await vm.RunWhenReadyAsync().WaitAsync(TimeSpan.FromSeconds(2));
        Assert.AreEqual(1, calls);
    }

    [TestMethod]
    public async Task ExistingArchive_StartsOnlyAfterChoiceAndConfirmsReplacementOnce()
    {
        var vm = new CalculationWorkflowViewModel("Test", SteampowerCalculationWorkflowService.StageNames,
            new(true, false, false), async session =>
            {
                Assert.AreEqual(CalculationStructureChoice.CurrentTree, session.StructureChoice);
                Assert.IsFalse(await session.ConfirmAsync("Заменить архив?", "Save?"));
            }, new SynchronizationContext());
        var completion = vm.RunWhenReadyAsync();
        Assert.IsFalse(vm.IsStarted);
        Assert.AreEqual(3, vm.StructureOptions.Count);
        Assert.AreEqual(CalculationStructureChoice.StoredArchive, vm.StructureChoice);
        vm.SelectedStructureChoice = CalculationStructureChoice.CurrentTree;

        vm.StartCommand.Execute(null);
        Assert.IsFalse(vm.CanStart);
        Assert.IsTrue(vm.IsConfirming);
        Assert.AreEqual("Заменить архив", vm.ConfirmYesText);
        Assert.IsTrue(vm.IsArchiveReplacement);
        Assert.AreEqual("Показать без сохранения", vm.ConfirmNoText);
        vm.ConfirmNoCommand.Execute(null);
        await completion.WaitAsync(TimeSpan.FromSeconds(2));
    }
}
