using EnergyGate.Clients.Common.ViewModels.Steampower.Dialogs;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class CalculationWorkflowViewModelTests
{
    [TestMethod]
    public void ChangingChoice_DoesNotRecreateStructureOptions()
    {
        var viewModel = CreateViewModel();
        var options = viewModel.StructureOptions;
        viewModel.SelectedStructureChoice = CalculationStructureChoice.CurrentTree;

        Assert.AreSame(options, viewModel.StructureOptions);
        Assert.AreEqual(3, viewModel.StructureOptions.Count);
        Assert.AreEqual(CalculationStructureChoice.CurrentTree, viewModel.SelectedStructureChoice);
    }

    [TestMethod]
    public async Task NewArchiveOffersSaveOnce()
    {
        var vm = new CalculationWorkflowViewModel("Расчёт", [], new(false, false, false),
            _ => Task.CompletedTask, new SynchronizationContext());
        var response = vm.ConfirmAsync("Сохранить новый архив?", "Сохранить?");
        Assert.AreEqual("Сохранить расчёт", vm.ConfirmYesText);
        Assert.IsFalse(vm.IsArchiveReplacement);
        vm.ConfirmYesCommand.Execute(null);
        Assert.IsTrue(await response.WaitAsync(TimeSpan.FromSeconds(2)));
        Assert.IsFalse(vm.IsConfirming);
    }

    [TestMethod]
    public async Task FrozenArchiveOpensStoredCalculationWithoutChoice()
    {
        CalculationStructureChoice? opened = null;
        var vm = new CalculationWorkflowViewModel("Расчёт", [], new(true, false, false, true),
            session => { opened = session.StructureChoice; return Task.CompletedTask; }, new SynchronizationContext());
        Assert.IsFalse(vm.CanStart);
        Assert.AreEqual(1, vm.StructureOptions.Count);
        await vm.RunWhenReadyAsync().WaitAsync(TimeSpan.FromSeconds(2));
        Assert.AreEqual(CalculationStructureChoice.StoredArchive, opened);
    }

    private static CalculationWorkflowViewModel CreateViewModel() => new(
        "Расчёт",
        [],
        new SteampowerPeriodPrecheckResult(true, true, true),
        _ => Task.CompletedTask,
        new SynchronizationContext());
}
