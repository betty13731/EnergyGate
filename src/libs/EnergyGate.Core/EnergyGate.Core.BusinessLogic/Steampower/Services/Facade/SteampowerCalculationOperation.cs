using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Services;

internal class SteampowerCalculationOperation(
    Guid id,
    ReportPeriod period,
    CalculationStructureChoice? structureChoice,
    bool replaceArchive,
    IReadOnlyList<string> stageNames)
{
    private readonly object _sync = new();
    private readonly List<SteampowerCalculationProgress> _progress = [];
    private readonly CancellationTokenSource _cancellation = new();
    private TaskCompletionSource<bool>? _confirmation;
    private string _state = "Running";
    private string? _confirmationTitle;
    private string? _confirmationMessage;
    private string? _error;
    private CalculationAuditReport? _audit;
    private SteampowerCalculationWorkflowResult? _result;
    private DateTimeOffset _updatedAt = DateTimeOffset.UtcNow;

    public Guid Id { get; } = id;
    public ReportPeriod Period { get; } = period;
    public CalculationStructureChoice? StructureChoice { get; } = structureChoice;
    public bool ReplaceArchive { get; } = replaceArchive;
    public CancellationToken CancellationToken => _cancellation.Token;

    public void Report(SteampowerCalculationProgressKind kind, string details, int stage) => Update(() =>
        _progress.Add(new SteampowerCalculationProgress(stageNames[stage], stage, stageNames.Count, details, kind)));

    public void SetAudit(CalculationAuditReport audit) => Update(() => _audit = audit);
    public void SetResult(SteampowerCalculationWorkflowResult result) => Update(() => _result = result);
    public void SetState(string state) => Update(() => _state = state);
    public void Fail(string error) => Update(() => { _error = error; _state = "Failed"; });

    public void WaitForConfirmation(string title, string message) => Update(() =>
    {
        _state = "AwaitingConfirmation";
        _confirmationTitle = title;
        _confirmationMessage = message;
        _confirmation = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
    });

    public async Task<bool> AwaitConfirmationAsync() =>
        await (_confirmation?.Task ?? throw new InvalidOperationException("Подтверждение не ожидается."))
            .WaitAsync(CancellationToken);

    public bool Confirm(bool accepted)
    {
        lock (_sync)
        {
            if (_state != "AwaitingConfirmation" || _confirmation is null) return false;
            _state = "Running";
            _confirmationTitle = null;
            _confirmationMessage = null;
            _updatedAt = DateTimeOffset.UtcNow;
            return _confirmation.TrySetResult(accepted);
        }
    }

    public bool Cancel()
    {
        lock (_sync)
        {
            if (_state is "Succeeded" or "Failed" or "Cancelled") return false;
            _cancellation.Cancel();
            _confirmation?.TrySetCanceled(CancellationToken);
            return true;
        }
    }

    public bool IsExpired(DateTimeOffset cutoff)
    {
        lock (_sync)
            return (_state is "Succeeded" or "Failed" or "Cancelled") && _updatedAt < cutoff;
    }

    public SteampowerCalculationWorkflowResult CreateStatus()
    {
        lock (_sync)
        {
            var result = _result ?? new SteampowerCalculationWorkflowResult(
                [], [], [], StructureChoice ?? CalculationStructureChoice.CurrentTree,
                false, _audit?.ArchiveFound ?? false, 0, 0, 0, null, false);
            return result with
            {
                OperationId = Id,
                OperationState = _state,
                Progress = _progress.ToArray(),
                Audit = _audit,
                ConfirmationTitle = _confirmationTitle,
                ConfirmationMessage = _confirmationMessage,
                ErrorMessage = _error ?? result.ErrorMessage
            };
        }
    }

    private void Update(Action update)
    {
        lock (_sync)
        {
            update();
            _updatedAt = DateTimeOffset.UtcNow;
        }
    }
}
