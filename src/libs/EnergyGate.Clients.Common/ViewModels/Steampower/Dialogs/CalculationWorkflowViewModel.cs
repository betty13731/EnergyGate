using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Abstractions.Interfaces.Steampower;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Clients.Common.ViewModels.Dialogs;

namespace EnergyGate.Clients.Common.ViewModels.Steampower.Dialogs;

/// <summary>Состояние окна выбора структуры, подтверждений и отображения хода расчёта.</summary>
public partial class CalculationWorkflowViewModel : DialogViewModelBase, ICalculationWorkflowSession
{
    private readonly IReadOnlyList<string> _stageNames;
    private readonly Func<ICalculationWorkflowSession, Task> _workflow;
    private readonly SteampowerPeriodPrecheckResult _precheck;
    // Коллекции привязаны к WPF; сообщения сценария могут приходить после асинхронных операций не из UI-контекста.
    private readonly SynchronizationContext _uiContext;
    private readonly TaskCompletionSource<bool> _workflowCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private TaskCompletionSource<bool>? _confirmation;
    private int _currentStage = -1;

    [ObservableProperty] private bool isStarted;
    [ObservableProperty] private bool isFinished;
    [ObservableProperty] private bool isConfirming;
    [ObservableProperty] private CalculationStructureChoice? selectedStructureChoice;
    [NotifyPropertyChangedFor(nameof(ConfirmYesText))]
    [NotifyPropertyChangedFor(nameof(IsArchiveReplacement))]
    [ObservableProperty] private string promptTitle = string.Empty;
    [ObservableProperty] private string promptMessage = string.Empty;

    public ObservableCollection<string> Stages { get; }
    public IReadOnlyList<CalculationStructureOption> StructureOptions { get; }
    public CalculationStructureChoice StructureChoice => SelectedStructureChoice
        ?? throw new InvalidOperationException("Выберите структуру расчёта.");
    public bool IsFrozenArchive => _precheck.IsFrozen;
    public bool IsArchiveReplacement => PromptTitle.StartsWith("Заменить", StringComparison.OrdinalIgnoreCase);
    public string ConfirmYesText => IsArchiveReplacement
        ? "Заменить архив"
        : "Сохранить расчёт";
    public string ConfirmNoText => "Показать без сохранения";
    public bool CanStart => _precheck.HasArchiveInDatabase && !_precheck.IsFrozen && !IsStarted;
    public bool CanBegin => !IsStarted && SelectedStructureChoice.HasValue;
    public bool CanCancel => CanStart;
    public override bool CanClose => !IsStarted || IsFinished;

    public async Task RunWhenReadyAsync()
    {
        if (!_precheck.HasArchiveInDatabase || _precheck.IsFrozen)
            await StartAsync();
        await _workflowCompletion.Task;
    }

    public CalculationWorkflowViewModel(string title, IReadOnlyList<string> stages, SteampowerPeriodPrecheckResult precheck, Func<ICalculationWorkflowSession, Task> workflow, SynchronizationContext uiContext)
    {
        Title = title;
        _stageNames = stages;
        _workflow = workflow;
        _precheck = precheck;
        _uiContext = uiContext;
        Stages = new ObservableCollection<string>(stages.Select(stage => $"○ {stage} — ожидает"));
        StructureOptions = CreateStructureOptions();
        SelectedStructureChoice = _precheck.DefaultStructureChoice;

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
        if (!CanBegin) return;
        IsStarted = true;
        OnPropertyChanged(nameof(CanStart));
        OnPropertyChanged(nameof(CanCancel));
        OnPropertyChanged(nameof(CanBegin));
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
    private void ConfirmYes() => ResolveConfirmation(true);

    [RelayCommand]
    private void ConfirmNo() => ResolveConfirmation(false);

    partial void OnSelectedStructureChoiceChanged(CalculationStructureChoice? value)
    {
        OnPropertyChanged(nameof(CanBegin));
    }

    private void ResolveConfirmation(bool answer)
    {
        var confirmation = _confirmation;
        if (confirmation is null) return;
        _confirmation = null;
        IsConfirming = false;
        confirmation.TrySetResult(answer);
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

    public async Task<bool> ConfirmAsync(string title, string message)
    {
        PromptTitle = title;
        PromptMessage = message;

        var confirmation = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _confirmation = confirmation;
        IsConfirming = true;
        return await confirmation.Task;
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
        IsFinished = true;
        OnPropertyChanged(nameof(CanStart));
        OnPropertyChanged(nameof(CanCancel));
        OnPropertyChanged(nameof(CanBegin));
        for (var index = 0; index < Stages.Count; index++)
            if (Stages[index].StartsWith("○ ", StringComparison.Ordinal))
                Stages[index] = $"— {_stageNames[index]} — пропущено";
        IsConfirming = false;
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

    private IReadOnlyList<CalculationStructureOption> CreateStructureOptions()
    {
        if (_precheck.IsFrozen)
            return [new(CalculationStructureChoice.StoredArchive, CalculationStructureChoice.StoredArchive.GetDescription())];
        var choices = new List<CalculationStructureChoice> { CalculationStructureChoice.CurrentTree };
        if (_precheck.CanUseArchivedStructures)
        {
            choices.Add(CalculationStructureChoice.ArchivedTree);
            choices.Add(CalculationStructureChoice.StoredArchive);
        }

        return choices
            .Select(choice => new CalculationStructureOption(choice, choice.GetDescription()))
            .ToArray();
    }
}

