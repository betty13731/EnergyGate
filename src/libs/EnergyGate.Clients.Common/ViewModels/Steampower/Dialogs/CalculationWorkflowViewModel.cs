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

    [ObservableProperty] private bool deleteArchiveAndCache;
    [ObservableProperty] private bool isStarted;
    [ObservableProperty] private bool isFinished;
    [ObservableProperty] private bool isConfirming;
    [ObservableProperty] private bool isStructureSelection;
    [ObservableProperty] private bool isBooleanConfirmation;
    [ObservableProperty] private CalculationStructureChoice? selectedStructureChoice;
    [ObservableProperty] private string promptTitle = string.Empty;
    [ObservableProperty] private string promptMessage = string.Empty;
    [ObservableProperty] private string footerMessage = string.Empty;

    public ObservableCollection<string> Stages { get; }
    public ObservableCollection<string> LogEntries { get; } = [];
    public ObservableCollection<CalculationStructureOption> StructureOptions { get; } = [];
    public CalculationStructureChoice StructureChoice => SelectedStructureChoice
        ?? throw new InvalidOperationException("Перед запуском нужно выбрать структуру расчёта.");
    public Task<bool> WorkflowCompletion => _workflowCompletion.Task;

    public bool CanStart => !IsStarted;
    public bool CanBegin => !IsStarted && SelectedStructureChoice.HasValue;
    public bool CanCancel => !IsStarted;
    public override bool CanClose => !IsStarted || IsFinished;
    public bool CanDeleteArchiveAndCache => _precheck.CanDeleteArchiveAndCache;
    public bool IsSettingsVisible => IsStructureSelection || IsStarted;
    public bool IsDeleteOptionVisible => IsSettingsVisible && CanDeleteArchiveAndCache;

    public CalculationWorkflowViewModel(string title, IReadOnlyList<string> stages, SteampowerPeriodPrecheckResult precheck, Func<ICalculationWorkflowSession, Task> workflow, SynchronizationContext uiContext)
    {
        Title = title;
        _stageNames = stages;
        _workflow = workflow;
        _precheck = precheck;
        _uiContext = uiContext;
        Stages = new ObservableCollection<string>(stages.Select(stage => $"○ {stage} — ожидает"));
        PromptTitle = "Выбор структуры расчёта";
        PromptMessage = _precheck.HasArchiveInDatabase
            ? "Архив за выбранный период найден в базе. Выберите источник структуры."
            : _precheck.HasArchivedWorkspaceInCache
                ? "Архива за выбранный период нет в базе, но найден кешированный снимок. Доступна текущая структура; кеш можно очистить."
                : "Архив за выбранный период не найден в базе и кеше. Выбрана текущая структура.";
        IsStructureSelection = true;
        SelectedStructureChoice = _precheck.DefaultStructureChoice;
        RefreshStructureOptions();

        WindowWidth = 780;
        WindowHeight = 540;
        MinWindowWidth = 680;
        MinWindowHeight = 480;
        CanResize = true;
        ShowOkButton = false;
        ShowCancelButton = false;
    }

    partial void OnIsStartedChanged(bool value)
    {
        OnPropertyChanged(nameof(IsSettingsVisible));
        OnPropertyChanged(nameof(IsDeleteOptionVisible));
    }

public record CalculationStructureOption(CalculationStructureChoice Choice, string Label);

    /// <summary>Запускает выбранный сценарий расчета и фиксирует его завершение или ошибку.</summary>
    [RelayCommand]
    private async Task StartAsync()
    {
        if (!CanBegin) return;
        IsStarted = true;
        IsStructureSelection = false;
        OnPropertyChanged(nameof(CanStart));
        OnPropertyChanged(nameof(CanCancel));
        OnPropertyChanged(nameof(CanBegin));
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

    partial void OnDeleteArchiveAndCacheChanged(bool value) => RefreshStructureOptions();

    partial void OnIsStructureSelectionChanged(bool value)
    {
        OnPropertyChanged(nameof(IsSettingsVisible));
        OnPropertyChanged(nameof(IsDeleteOptionVisible));
    }

    partial void OnSelectedStructureChoiceChanged(CalculationStructureChoice? value)
    {
        OnPropertyChanged(nameof(CanBegin));
        if (!value.HasValue) return;
        var option = StructureOptions.FirstOrDefault(item => item.Choice == value.Value);
        var label = option?.Label ?? value.Value.GetDescription();
        AddMessage($"Выбран вариант: {label}.");
    }

    private void ResolveConfirmation(bool answer)
    {
        _confirmation?.TrySetResult(answer);
        _confirmation = null;
        IsConfirming = false;
        AddMessage(answer ? "Подтверждено." : "Отклонено.");
    }

    public void StartStage(string name)
    {
        RunOnUiThread(() =>
        {
            _currentStage = FindStage(name);
            if (_currentStage >= 0)
                Stages[_currentStage] = $"▶ {name} — выполняется";
            AddMessage(name);
        });
    }

    public void CompleteStage(string details)
    {
        RunOnUiThread(() =>
        {
            if (_currentStage >= 0)
                Stages[_currentStage] = $"✓ {_stageNames[_currentStage]} — {details}";
            _currentStage = -1;
            AddMessage(details);
        });
    }

    public void FailStage(string details)
    {
        RunOnUiThread(() =>
        {
            if (_currentStage >= 0)
                Stages[_currentStage] = $"✗ {_stageNames[_currentStage]} — ошибка";
            _currentStage = -1;
            AddMessage(details);
            Finish();
        });
    }

    public void AddMessage(string message)
    {
        RunOnUiThread(() => LogEntries.Add($"{DateTime.Now:HH:mm:ss}  {message}"));
    }

    public async Task<bool> ConfirmAsync(string title, string message)
    {
        PromptTitle = title;
        PromptMessage = message;
        IsStructureSelection = false;
        IsBooleanConfirmation = true;
        IsConfirming = true;
        AddMessage($"{title}: требуется подтверждение.");
        _confirmation = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        return await _confirmation.Task;
    }

    public void Stop(string message)
    {
        RunOnUiThread(() =>
        {
            if (_currentStage >= 0)
                Stages[_currentStage] = $"■ {_stageNames[_currentStage]} — остановлено";
            _currentStage = -1;
            AddMessage(message);
            Finish();
        });
    }

    public void Complete(string message)
    {
        RunOnUiThread(() =>
        {
            AddMessage(message);
            Finish();
        });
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
        FooterMessage = LogEntries.LastOrDefault() ?? string.Empty;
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

    private void RefreshStructureOptions()
    {
        StructureOptions.Clear();
        StructureOptions.Add(new CalculationStructureOption(CalculationStructureChoice.CurrentTree, CalculationStructureChoice.CurrentTree.GetDescription()));
        if (_precheck.CanUseArchivedStructures && !DeleteArchiveAndCache)
        {
            StructureOptions.Add(new CalculationStructureOption(CalculationStructureChoice.ArchivedTree, CalculationStructureChoice.ArchivedTree.GetDescription()));
            StructureOptions.Add(new CalculationStructureOption(CalculationStructureChoice.StoredArchive, CalculationStructureChoice.StoredArchive.GetDescription()));
        }

        if (SelectedStructureChoice.HasValue && !StructureOptions.Any(option => option.Choice == SelectedStructureChoice.Value))
            SelectedStructureChoice = DeleteArchiveAndCache
                ? CalculationStructureChoice.CurrentTree
                : _precheck.DefaultStructureChoice;
    }
}

