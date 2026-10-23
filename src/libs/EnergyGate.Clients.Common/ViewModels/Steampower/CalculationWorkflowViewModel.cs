using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnergyGate.Clients.Common.Abstractions.Interfaces;

namespace EnergyGate.Clients.Common.ViewModels.Steampower;

public partial class CalculationWorkflowViewModel : DialogViewModelBase, ICalculationWorkflowSession
{
    private readonly IReadOnlyList<string> _stageNames;
    private readonly Func<ICalculationWorkflowSession, Task> _workflow;
    private readonly TaskCompletionSource<bool> _workflowCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private TaskCompletionSource<bool>? _confirmation;
    private int _currentStage = -1;

    [ObservableProperty] private bool deleteArchiveAndCache;
    [ObservableProperty] private bool isStarted;
    [ObservableProperty] private bool isFinished;
    [ObservableProperty] private bool isConfirming;
    [ObservableProperty] private string promptTitle = string.Empty;
    [ObservableProperty] private string promptMessage = string.Empty;
    [ObservableProperty] private string footerMessage = string.Empty;

    public ObservableCollection<string> Stages { get; }
    public ObservableCollection<string> LogEntries { get; } = [];
    public Task<bool> WorkflowCompletion => _workflowCompletion.Task;

    public bool CanStart => !IsStarted;
    public bool CanCancel => !IsStarted;
    public override bool CanClose => !IsStarted || IsFinished;

    public CalculationWorkflowViewModel(string title, IReadOnlyList<string> stages, Func<ICalculationWorkflowSession, Task> workflow)
    {
        Title = title;
        _stageNames = stages;
        _workflow = workflow;
        Stages = new ObservableCollection<string>(stages.Select(stage => $"○ {stage} — ожидает"));

        WindowWidth = 780;
        WindowHeight = 680;
        MinWindowWidth = 680;
        MinWindowHeight = 560;
        CanResize = true;
        ShowOkButton = false;
        ShowCancelButton = false;
    }

    [RelayCommand]
    private async Task StartAsync()
    {
        if (IsStarted) return;
        IsStarted = true;
        OnPropertyChanged(nameof(CanStart));
        OnPropertyChanged(nameof(CanCancel));
        AddMessage("Формирование запущено.");
        try
        {
            await _workflow(this);
            _workflowCompletion.TrySetResult(true);
        }
        catch (Exception exception)
        {
            FailStage($"Ошибка формирования расчёта: {exception.Message}");
            _workflowCompletion.TrySetException(exception);
        }
    }

    [RelayCommand]
    private void CancelWorkflow()
    {
        if (!IsStarted)
        {
            _workflowCompletion.TrySetResult(false);
            Close(false);
        }
    }

    [RelayCommand]
    private void CloseDialog()
    {
        Close(true);
    }

    [RelayCommand]
    private void ConfirmYes() => ResolveConfirmation(true);

    [RelayCommand]
    private void ConfirmNo() => ResolveConfirmation(false);

    private void ResolveConfirmation(bool answer)
    {
        _confirmation?.TrySetResult(answer);
        _confirmation = null;
        IsConfirming = false;
        AddMessage(answer ? "Подтверждено." : "Отклонено.");
    }

    public void StartStage(string name)
    {
        _currentStage = FindStage(name);
        if (_currentStage >= 0)
            Stages[_currentStage] = $"▶ {name} — выполняется";
        AddMessage(name);
    }

    public void CompleteStage(string details)
    {
        if (_currentStage >= 0)
            Stages[_currentStage] = $"✓ {_stageNames[_currentStage]} — {details}";
        _currentStage = -1;
        AddMessage(details);
    }

    public void FailStage(string details)
    {
        if (_currentStage >= 0)
            Stages[_currentStage] = $"✗ {_stageNames[_currentStage]} — ошибка";
        _currentStage = -1;
        AddMessage(details);
        Finish();
    }

    public void AddMessage(string message)
    {
        LogEntries.Add($"{DateTime.Now:HH:mm:ss}  {message}");
    }

    public async Task<bool> ConfirmAsync(string title, string message)
    {
        PromptTitle = title;
        PromptMessage = message;
        IsConfirming = true;
        AddMessage($"{title}: требуется подтверждение.");
        _confirmation = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        return await _confirmation.Task;
    }

    public void Stop(string message)
    {
        if (_currentStage >= 0)
            Stages[_currentStage] = $"■ {_stageNames[_currentStage]} — остановлено";
        _currentStage = -1;
        AddMessage(message);
        Finish();
    }

    public void Complete(string message)
    {
        AddMessage(message);
        Finish();
    }

    private int FindStage(string name)
    {
        for (var index = 0; index < _stageNames.Count; index++)
            if (_stageNames[index] == name) return index;
        return -1;
    }

    private void Finish()
    {
        IsFinished = true;
        OnPropertyChanged(nameof(CanStart));
        OnPropertyChanged(nameof(CanCancel));
        for (var index = 0; index < Stages.Count; index++)
            if (Stages[index].StartsWith("○ ", StringComparison.Ordinal))
                Stages[index] = $"— {_stageNames[index]} — пропущено";
        IsConfirming = false;
        FooterMessage = LogEntries.LastOrDefault() ?? string.Empty;
    }
}

