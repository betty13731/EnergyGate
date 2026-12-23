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
        viewModel.SelectedStructureChoice = CalculationStructureChoice.ArchivedTree;

        Assert.AreSame(options, viewModel.StructureOptions);
        Assert.AreEqual(2, viewModel.StructureOptions.Count);
        Assert.AreEqual(CalculationStructureChoice.ArchivedTree, viewModel.SelectedStructureChoice);
    }

    [TestMethod]
    public async Task FrozenArchiveCannotStartSaving()
    {
        var vm = new CalculationWorkflowViewModel("Расчёт", [], new(true, false, false, true),
            true, _ => throw new AssertFailedException("Запущено сохранение защищённого архива."), new SynchronizationContext());
        Assert.IsFalse(vm.CanStart);
        await vm.RunWhenReadyAsync().WaitAsync(TimeSpan.FromSeconds(2));
        Assert.IsFalse(vm.IsStarted);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ArchiveOpensStoredCalculationWithoutChoice(bool frozen)
    {
        CalculationStructureChoice? opened = null;
        var vm = new CalculationWorkflowViewModel("Расчёт", [], new(true, false, false, frozen),
            false, session => { opened = session.StructureChoice; return Task.CompletedTask; }, new SynchronizationContext());
        Assert.IsFalse(vm.CanStart);
        Assert.AreEqual(1, vm.StructureOptions.Count);
        await vm.RunWhenReadyAsync().WaitAsync(TimeSpan.FromSeconds(2));
        Assert.AreEqual(CalculationStructureChoice.StoredArchive, opened);
    }

    private static CalculationWorkflowViewModel CreateViewModel() => new(
        "Расчёт",
        [],
        new SteampowerPeriodPrecheckResult(true, true, true),
        true,
        _ => Task.CompletedTask,
        new SynchronizationContext());
}
