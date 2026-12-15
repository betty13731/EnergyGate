using EnergyGate.Clients.Common.ViewModels.Steampower.Dialogs;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class CalculationWorkflowViewModelTests
{
    [TestMethod]
    public void ChangingDeleteOption_DoesNotRecreateStructureOptions()
    {
        var viewModel = CreateViewModel();
        var options = viewModel.StructureOptions;
        viewModel.SelectedStructureChoice = CalculationStructureChoice.CurrentTree;

        viewModel.ReplaceArchive = true;
        viewModel.ReplaceArchive = false;

        Assert.AreSame(options, viewModel.StructureOptions);
        Assert.AreEqual(3, viewModel.StructureOptions.Count);
        Assert.AreEqual(CalculationStructureChoice.CurrentTree, viewModel.SelectedStructureChoice);
    }

    [TestMethod]
    public void SelectingArchivedStructureClearsReplacement()
    {
        var viewModel = CreateViewModel();
        viewModel.SelectedStructureChoice = CalculationStructureChoice.CurrentTree;
        viewModel.ReplaceArchive = true;
        viewModel.SelectedStructureChoice = CalculationStructureChoice.StoredArchive;
        Assert.IsFalse(viewModel.ReplaceArchive);
        Assert.IsTrue(viewModel.CanBegin);
    }

    private static CalculationWorkflowViewModel CreateViewModel() => new(
        "Расчёт",
        [],
        new SteampowerPeriodPrecheckResult(true, true, true),
        _ => Task.CompletedTask,
        new SynchronizationContext());
}