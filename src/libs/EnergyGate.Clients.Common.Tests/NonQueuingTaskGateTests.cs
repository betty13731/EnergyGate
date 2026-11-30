using EnergyGate.Clients.Common.Services;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class NonQueuingTaskGateTests
{
    [TestMethod]
    public async Task TryStart_SkipsOverlappingOperation_AndAcceptsNextAfterCompletion()
    {
        var gate = new NonQueuingTaskGate();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondOperationStarted = false;

        Assert.IsTrue(gate.TryStart(async () =>
        {
            started.TrySetResult();
            await release.Task;
        }));
        var activeTask = gate.ActiveTask;
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.IsFalse(gate.TryStart(() =>
        {
            secondOperationStarted = true;
            return Task.CompletedTask;
        }));
        Assert.IsFalse(secondOperationStarted);
        Assert.AreSame(activeTask, gate.ActiveTask);

        release.TrySetResult();
        await activeTask.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.IsTrue(gate.TryStart(() => Task.CompletedTask));
        await gate.ActiveTask.WaitAsync(TimeSpan.FromSeconds(5));
    }
}
