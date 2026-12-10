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

        viewModel.DeleteArchiveAndCache = true;
        viewModel.DeleteArchiveAndCache = false;

        Assert.AreSame(options, viewModel.StructureOptions);
        Assert.AreEqual(3, viewModel.StructureOptions.Count);
        Assert.AreEqual(CalculationStructureChoice.CurrentTree, viewModel.SelectedStructureChoice);
    }

    [TestMethod]
    public void ChangingDeleteOption_SelectsCurrentTreeWhenArchiveWasSelected()
    {
        var viewModel = CreateViewModel();
        var options = viewModel.StructureOptions;
        viewModel.SelectedStructureChoice = CalculationStructureChoice.StoredArchive;

        viewModel.DeleteArchiveAndCache = true;

        Assert.AreSame(options, viewModel.StructureOptions);
        Assert.AreEqual(CalculationStructureChoice.CurrentTree, viewModel.SelectedStructureChoice);
        Assert.AreEqual(CalculationStructureChoice.CurrentTree, viewModel.StructureChoice);
    }

    [TestMethod]
    public void SelectingArchivedStructureWhileDeleteIsEnabled_RestoresCurrentTree()
    {
        var viewModel = CreateViewModel();
        viewModel.DeleteArchiveAndCache = true;

        viewModel.SelectedStructureChoice = CalculationStructureChoice.StoredArchive;

        Assert.AreEqual(CalculationStructureChoice.CurrentTree, viewModel.SelectedStructureChoice);
        Assert.IsTrue(viewModel.CanBegin);
    }

    private static CalculationWorkflowViewModel CreateViewModel() => new(
        "Расчёт",
        [],
        new SteampowerPeriodPrecheckResult(true, true, true),
        _ => Task.CompletedTask,
        new SynchronizationContext());
}