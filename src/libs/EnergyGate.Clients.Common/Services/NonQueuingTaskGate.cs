namespace EnergyGate.Clients.Common.Services;

public class NonQueuingTaskGate
{
    private readonly object _sync = new();
    private Task _activeTask = Task.CompletedTask;

    public Task ActiveTask
    {
        get
        {
            lock (_sync)
                return _activeTask;
        }
    }

    public bool TryStart(Func<Task> operation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        lock (_sync)
        {
            if (!_activeTask.IsCompleted)
                return false;

            _activeTask = Task.Run(operation);
            return true;
        }
    }
}
