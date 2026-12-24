using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnergyGate.Clients.Common.Abstractions.Interfaces.Steampower;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Clients.Common.ViewModels.Dialogs;

namespace EnergyGate.Clients.Common.ViewModels.Steampower.Dialogs;

/// <summary>Состояние окна выбора структуры и отображения хода расчёта.</summary>
public partial class CalculationWorkflowViewModel : DialogViewModelBase, ICalculationWorkflowSession
{
    private readonly IReadOnlyList<string> _stageNames;
    private readonly Func<ICalculationWorkflowSession, Task> _workflow;
    private readonly bool _publish;
    private readonly CancellationTokenSource _cancellation = new();
    // Сообщения сценария могут приходить после асинхронных операций вне UI-контекста.
    private readonly SynchronizationContext _uiContext;
    private readonly TaskCompletionSource<bool> _workflowCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _currentStage = -1;

    [ObservableProperty] private bool isStarted;
    [ObservableProperty] private bool isFinished;
    [ObservableProperty] private CalculationStructureChoice? selectedStructureChoice;

    public ObservableCollection<string> Stages { get; }
    public IReadOnlyList<CalculationStructureOption> StructureOptions { get; }
    public CalculationStructureChoice StructureChoice => SelectedStructureChoice
        ?? throw new InvalidOperationException("Выберите структуру расчёта.");
    public string StartActionText => StructureChoice == CalculationStructureChoice.StoredArchive
        ? "Открыть сохранённый расчёт"
        : "Рассчитать и сохранить";
    public CancellationToken CancellationToken { get; }
    public bool IsFrozenArchive { get; }
    public bool ShowStructureChoice => CanStart && StructureOptions.Count > 1;
    public bool CanStart => _publish && !IsFrozenArchive && !IsStarted && !IsFinished;
    public bool CanBegin => !IsStarted && !IsFinished && StructureOptions.Any(option => option.Choice == SelectedStructureChoice);
    public bool CanCancel => !IsFinished && !CancellationToken.IsCancellationRequested;
    public override bool CanClose => !IsStarted || IsFinished;

    public async Task RunWhenReadyAsync()
    {
        try
        {
            if (!_publish)
                await StartAsync();
            else if (IsFrozenArchive)
            {
                Finish();
                return;
            }
            else if (StructureOptions.Count == 1)
                await StartAsync();
            await _workflowCompletion.Task;
        }
        finally { _cancellation.Dispose(); }
    }

    public CalculationWorkflowViewModel(string title, IReadOnlyList<string> stages, SteampowerPeriodPrecheckResult precheck, bool publish, Func<ICalculationWorkflowSession, Task> workflow, SynchronizationContext uiContext)
    {
        Title = title;
        _stageNames = stages;
        _workflow = workflow;
        _publish = publish;
        IsFrozenArchive = precheck.IsFrozen;
        CancellationToken = _cancellation.Token;
        _uiContext = uiContext;
        Stages = new ObservableCollection<string>(stages.Select(stage => $"○ {stage} — ожидает"));
        StructureOptions = CreateStructureOptions(precheck);
        SelectedStructureChoice = StructureOptions[0].Choice;

        WindowWidth = 560;
        WindowHeight = 360;
        MinWindowWidth = 500;
        MinWindowHeight = 300;
        CanResize = true;
        ShowOkButton = false;
        ShowCancelButton = false;
    }

    public record CalculationStructureOption(CalculationStructureChoice Choice, string Label);

    /// <summary>Запускает выбранный сценарий расчета и фиксирует его завершение или ошибку.</summary>
    [RelayCommand]
    private async Task StartAsync()
    {
        if (!CanBegin || (_publish && IsFrozenArchive && StructureChoice != CalculationStructureChoice.StoredArchive)) return;
        IsStarted = true;
        OnPropertyChanged(nameof(CanStart));
        OnPropertyChanged(nameof(ShowStructureChoice));
        OnPropertyChanged(nameof(CanCancel));
        OnPropertyChanged(nameof(CanBegin));
        try
        {
            await _workflow(this);
            Complete();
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
        if (!CanCancel) return;
        if (IsStarted)
        {
            _cancellation.Cancel();
            OnPropertyChanged(nameof(CanCancel));
        }
        else
        {
            Finish();
            _workflowCompletion.TrySetResult(false);
            Close(false);
        }
    }

    partial void OnSelectedStructureChoiceChanged(CalculationStructureChoice? value)
    {
        OnPropertyChanged(nameof(CanBegin));
        OnPropertyChanged(nameof(StartActionText));
    }

    public void StartStage(string name)
    {
        RunOnUiThread(() =>
        {
            _currentStage = FindStage(name);
            if (_currentStage >= 0)
                Stages[_currentStage] = $"▶ {name} — выполняется";
        });
    }

    public void CompleteStage(string details)
    {
        RunOnUiThread(() =>
        {
            if (_currentStage >= 0)
                Stages[_currentStage] = $"✓ {_stageNames[_currentStage]} — {details}";
            _currentStage = -1;
        });
    }

    public void FailStage(string details)
    {
        RunOnUiThread(() =>
        {
            if (_currentStage >= 0)
                Stages[_currentStage] = $"✗ {_stageNames[_currentStage]} — ошибка";
            _currentStage = -1;
            Finish();
        });
    }

    public void Stop(string message)
    {
        RunOnUiThread(() =>
        {
            if (_currentStage >= 0)
                Stages[_currentStage] = $"■ {_stageNames[_currentStage]} — остановлено";
            _currentStage = -1;
            Finish();
        });
    }

    public void Complete()
    {
        RunOnUiThread(Finish);
    }

    private int FindStage(string name)
    {
        for (var index = 0; index < _stageNames.Count; index++)
            if (_stageNames[index] == name) return index;
        return -1;
    }

    private void Finish()
    {
        if (IsFinished) return;
        IsFinished = true;
        OnPropertyChanged(nameof(CanStart));
        OnPropertyChanged(nameof(ShowStructureChoice));
        OnPropertyChanged(nameof(CanCancel));
        OnPropertyChanged(nameof(CanBegin));
        for (var index = 0; index < Stages.Count; index++)
            if (Stages[index].StartsWith("○ ", StringComparison.Ordinal))
                Stages[index] = $"— {_stageNames[index]} — пропущено";
    }

    private void RunOnUiThread(Action action)
    {
        if (SynchronizationContext.Current == _uiContext)
        {
            action();
            return;
        }

        _uiContext.Send(static state => ((Action)state!).Invoke(), action);
    }

    private IReadOnlyList<CalculationStructureOption> CreateStructureOptions(SteampowerPeriodPrecheckResult precheck)
    {
        if (!_publish || IsFrozenArchive)
            return [new(CalculationStructureChoice.StoredArchive, "Открыть сохранённый расчёт")];
        if (!precheck.HasArchiveInDatabase)
            return [new(CalculationStructureChoice.CurrentTree, CalculationStructureChoice.CurrentTree.GetDescription())];

        var choices = new List<CalculationStructureOption>
        {
            new(CalculationStructureChoice.StoredArchive, "Открыть сохранённый расчёт"),
            new(CalculationStructureChoice.CurrentTree, CalculationStructureChoice.CurrentTree.GetDescription())
        };
        choices.Add(new(CalculationStructureChoice.ArchivedTree, CalculationStructureChoice.ArchivedTree.GetDescription()));

        return choices;
    }
}

