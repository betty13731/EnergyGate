using EnergyGate.Clients.Common.ViewModels.Steampower.Dialogs;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Services;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class CalculationDialogTests
{
    [TestMethod]
    public async Task CancellingBeforeStartDoesNotRunCalculation()
    {
        var calls = 0;
        var vm = new CalculationWorkflowViewModel("Test", SteampowerCalculationWorkflowService.StageNames,
            new(true, false, false), true, _ => { calls++; return Task.CompletedTask; }, new SynchronizationContext());
        var completion = vm.RunWhenReadyAsync();

        vm.CancelWorkflowCommand.Execute(null);
        await completion.WaitAsync(TimeSpan.FromSeconds(2));

        Assert.AreEqual(0, calls);
        Assert.IsFalse(vm.CanStart);
    }

    [TestMethod]
    public async Task MissingArchiveStartsOnlyWhenUserRequestsSave()
    {
        var calls = 0;
        var vm = new CalculationWorkflowViewModel("Test", SteampowerCalculationWorkflowService.StageNames,
            new(false, true, true), true, session =>
            {
                calls++;
                Assert.AreEqual(CalculationStructureChoice.CurrentTree, session.StructureChoice);
                return Task.CompletedTask;
            }, new SynchronizationContext());
        var completion = vm.RunWhenReadyAsync();
        Assert.IsTrue(vm.CanStart);
        Assert.AreEqual(0, calls);
        vm.StartCommand.Execute(null);
        await completion.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.AreEqual(1, calls);
    }

    [TestMethod]
    public async Task ArchivedStructureStartsOnceAndCancellationReachesWorkflow()
    {
        var calls = 0;
        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var vm = new CalculationWorkflowViewModel("Test", SteampowerCalculationWorkflowService.StageNames,
            new(true, false, false), true, async session =>
            {
                calls++;
                Assert.AreEqual(CalculationStructureChoice.ArchivedTree, session.StructureChoice);
                using var registration = session.CancellationToken.Register(() => cancelled.TrySetResult());
                await cancelled.Task.WaitAsync(TimeSpan.FromSeconds(2));
            }, new SynchronizationContext());
        var completion = vm.RunWhenReadyAsync();
        Assert.IsFalse(vm.IsStarted);
        Assert.AreEqual(2, vm.StructureOptions.Count);
        vm.SelectedStructureChoice = CalculationStructureChoice.ArchivedTree;

        vm.StartCommand.Execute(null);
        vm.StartCommand.Execute(null);
        Assert.IsFalse(vm.CanStart);
        Assert.AreEqual(1, calls);
        vm.CancelWorkflowCommand.Execute(null);
        await completion.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.IsTrue(vm.IsFinished);
    }
}
