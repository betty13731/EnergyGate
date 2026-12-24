using CommunityToolkit.Mvvm.ComponentModel;
using EnergyGate.Clients.Common.Services.Steampower;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using CommunityToolkit.Mvvm.Messaging.Messages;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Abstractions.Interfaces.Steampower;
using EnergyGate.Clients.Common.Messages.Steampower;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Clients.Common.Models.Steampower;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace EnergyGate.Clients.Common.ViewModels.Steampower;

/// <summary>Общее состояние Steampower и маршрутизация команд между рабочими вкладками.</summary>
public partial class MainViewModel : ViewModelBase,    IRecipient<NodeSelectedMessage>,
    IRecipient<SteampowerWorkflowProgressMessage>,
    IRecipient<ServiceStatusItemMessage>
{
    private readonly IMessenger messenger;
    private readonly ICalculationWorkflowDialogService calculationWorkflowDialogService;
    internal IReportExportWorkflow? ReportExportWorkflow { get; }
    private bool hasAttemptedInitialLoad;
    private bool unifiedWorkspace;
    private bool isSyncingNavigationSelection;
    private bool hasAttemptedInitialPortLoad;
    private bool isSyncingPeriodSelection;
    private bool periodLoadPending;

    public void UseUnifiedWorkspace()
    {
        unifiedWorkspace = true;
        SelectedTabIndex = (int)WorkspaceTab.UnifiedBalance;
    }

    public bool IsMonitoringSectionSelected => SelectedMainSectionIndex == 0;
    public bool IsCalculationSectionSelected => SelectedMainSectionIndex == 1;
    public object ActiveWorkspace => IsMonitoringSectionSelected ? PortWorkspace : this;
    public bool IsDevelopment { get; }
    public bool CanExpandTree => CanToggleActiveTree();

    [RelayCommand]
    private void ShowMonitoring() => SelectedMainSectionIndex = 0;

    [RelayCommand]
    private void ShowCalculation() => SelectedMainSectionIndex = 1;
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
    [NotifyCanExecuteChangedFor(nameof(CalculateAndSaveCommand))]
    [NotifyCanExecuteChangedFor(nameof(ExportSelectedTabCommand))]
    private bool isBusy;
    [ObservableProperty] private string status = "Готово";
    [ObservableProperty] private string message = "Готово";
    [ObservableProperty] private DateTime selectedDate;
    [ObservableProperty] private int selectedMainSectionIndex = 1;
    [ObservableProperty] private int selectedCalculationSectionIndex;
    public DateTime MaxReportDate => DateTime.Today;
    
    private WorkspaceTab SelectedTab => (WorkspaceTab)SelectedTabIndex;
    public event EventHandler? CalculationResultApplied;
    [ObservableProperty] private ArchivePeriod selectedChoice = ArchivePeriod.Monthly;
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ToggleActiveTreeCommand))]
    [NotifyPropertyChangedFor(nameof(CanExpandTree))]
    [NotifyCanExecuteChangedFor(nameof(ExportSelectedTabCommand))]
    private int selectedTabIndex;
    [ObservableProperty] private ReportPeriod? selectedPeriod;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PeriodActionText))]
    private bool hasArchiveForSelectedPeriod;
    [ObservableProperty] private NodeViewModel? selectedNode;
    [ObservableProperty] private IReadOnlyList<WorkspaceNodeViewModel> allNodes = [];
    [ObservableProperty] private IReadOnlyList<WorkspaceNodeViewModel> pointNodes = [];
    [ObservableProperty] private IReadOnlyList<WorkspaceNodeViewModel> reportNodes = [];
    [ObservableProperty] private IReadOnlyList<WorkspaceNodeViewModel> totalNodes = [];
    [ObservableProperty] private IReadOnlyList<WorkspaceNodeViewModel> inputNodes = [];
    [ObservableProperty] private IReadOnlyList<WorkspaceNodeViewModel> pointOptions = [];
    [ObservableProperty] private IReadOnlyList<DailyMeasurementViewModel> dailyMeasurements = [];
    [ObservableProperty] private IReadOnlyList<DailyMeasurementViewModel> selectedDailyMeasurements = [];
    [ObservableProperty] private IReadOnlyList<DatabaseAvailabilityDto> databaseAvailability = [];
    public CalculationViewModel Calculation { get; }
    private readonly Lazy<SppReportViewModel> sppReport;
    private readonly Lazy<PortWorkspaceViewModel> portWorkspace;
    public SppReportViewModel SppReport => sppReport.Value;
    public PointsViewModel Points { get; }
    public TemplatesViewModel Templates { get; }
    public SummaryViewModel Summary { get; }
    public PortWorkspaceViewModel PortWorkspace => portWorkspace.Value;
    public IRelayCommand EditTemplateNodeCommand => Templates.EditTemplateNodeCommand;

    /// <summary>Запускает предпросмотр отчета активной вкладки.</summary>
    public void Receive(ServiceStatusItemMessage message)
    {
        Status = message.Item.ServiceStatus.ToString();
        Message = message.Item.Message;
    }

    /// <summary>Запускает экспорт данных активной вкладки.</summary>
    [RelayCommand(CanExecute = nameof(CanExportSelectedTab))]
    private void ExportSelectedTab() => GetSelectedTabActions().Export?.Execute(null);

    private (IRelayCommand? Export, Action? ToggleTree) GetSelectedTabActions() => SelectedTab switch
    {
        WorkspaceTab.UnifiedBalance when unifiedWorkspace => (Calculation.ExportUnifiedCommand, ToggleUnifiedTree),
        WorkspaceTab.Templates => (Templates.ExportSelectedTemplateCommand, Templates.ToggleTreeExpansion),
        _ when unifiedWorkspace => (null, null),
        WorkspaceTab.Calculation => (Calculation.ExportExcelCommand, Calculation.ToggleTreeExpansion),
        WorkspaceTab.SppReport => (SppReport.ExportExcelCommand, SppReport.ToggleTreeExpansion),
        WorkspaceTab.Totals => (Summary.ExportTotalsCommand, Summary.ToggleTreeExpansion),
        WorkspaceTab.UnifiedBalance => (null, ToggleUnifiedTree),
        WorkspaceTab.Points => (Points.ExportExcelCommand, null),
        WorkspaceTab.Input => (Summary.ExportInputCommand, null),
        _ => (null, null)
    };


    private bool CanExportSelectedTab() => (!unifiedWorkspace || !IsBusy)
        && GetSelectedTabActions().Export?.CanExecute(null) == true;

    [RelayCommand(CanExecute = nameof(CanToggleActiveTree))]
    private void ToggleActiveTree() => GetSelectedTabActions().ToggleTree?.Invoke();

    private bool CanToggleActiveTree() => GetSelectedTabActions().ToggleTree is not null;

    public MainViewModel(
        IUiServices uiServices,
        IConfiguration configuration,
        ILogger<PortWorkspaceViewModel> portWorkspaceLogger,
        PortSchemeViewModel portScheme,
        IReportExportWorkflow? reportExportWorkflow = null)
    {
        ValidateChartProvider(configuration["Charts:Provider"]);
        IsDevelopment = configuration.GetValue<bool>("AppOptions:Development");
        ReportExportWorkflow = reportExportWorkflow;
        this.messenger = WeakReferenceMessenger.Default;
        portWorkspace = new Lazy<PortWorkspaceViewModel>(() =>
        {
            var workspace = new PortWorkspaceViewModel(this.messenger, portWorkspaceLogger, portScheme);
            workspace.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(PortWorkspaceViewModel.IsBusy))
                {
                    RefreshCommand.NotifyCanExecuteChanged();
                    TryLoadPortWorkspaceOnce();
                }
            };
            return workspace;
        });
        calculationWorkflowDialogService = uiServices;
        this.messenger.RegisterAll(this);
        var period = ReportPeriod.Current(DateTime.Today);
        selectedDate = period.Date;
        selectedChoice = period.Choice;
        selectedPeriod = period;
        Calculation = new(this, uiServices, uiServices);
        sppReport = new Lazy<SppReportViewModel>(() => new(this, uiServices, uiServices));
        Points = new(this, uiServices, uiServices);
        Templates = new(this, uiServices, uiServices, uiServices);
        Summary = new(this, uiServices, uiServices);

    }

    private static void ValidateChartProvider(string? value)
    {
        if (!string.IsNullOrWhiteSpace(value)
            && !string.Equals(value, "OxyPlot", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                $"Неизвестный Charts:Provider '{value}'. Допустимое значение: OxyPlot.");
    }

    internal async Task<TResponse> SendRequestAsync<TRequest, TResponse>(TRequest request)
        where TRequest : AsyncRequestMessage<TResponse>
    {
        messenger.Send(request);
        if (!request.HasReceivedResponse)
            throw new InvalidOperationException($"Обработчик {request.GetType().Name} не зарегистрирован в шине сообщений.");
        return await request;
    }

    public void Receive(NodeSelectedMessage message) => SelectedNode = message.Node;

    public void Receive(SteampowerWorkflowProgressMessage message)
    {
        Message = message.Details;
        if (message.IsFailed)
        {
            Status = $"Ошибка на этапе: {message.StageName}";
        }
        else if (!string.IsNullOrEmpty(message.StageName))
        {
            Status = $"Этап [{message.StageIndex + 1}/{message.TotalStages}]: {message.StageName}";
        }
    }

    partial void OnSelectedNodeChanging(NodeViewModel? value)
    {
        if (SelectedNode is not null) SelectedNode.IsSelected = false;
        if (value is not null) value.IsSelected = true;
    }
    partial void OnSelectedNodeChanged(NodeViewModel? value)
    {
        UpdateSelectedDailyMeasurements();
        ExportSelectedTabCommand.NotifyCanExecuteChanged();
    }

    private void UpdateSelectedDailyMeasurements() =>
        SelectedDailyMeasurements = SelectedNode is WorkspaceNodeViewModel workspace
            ? DailyMeasurements.Where(item => item.DeviceId == workspace.Id).ToList()
            : [];
    [RelayCommand]
    private Task LoadAsync()
    {
        if (hasAttemptedInitialLoad)
            return Task.CompletedTask;

        hasAttemptedInitialLoad = true;
        return LoadPeriodAsync(publish: false);
    }

    [RelayCommand(CanExecute = nameof(CanRefresh))]
    private async Task RefreshAsync()
    {
        if (IsBusy) return;
        if (SelectedTab == WorkspaceTab.Ports)
        {
            await PortWorkspace.RefreshCommand.ExecuteAsync(null);
            PortWorkspace.CheckAvailabilityCommand.Execute(null);
            return;
        }

        await LoadPeriodAsync(publish: false);
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ArchiveProtectionAction))]
    [NotifyPropertyChangedFor(nameof(PeriodActionText))]
    [NotifyCanExecuteChangedFor(nameof(CalculateAndSaveCommand))]
    private bool isArchiveFrozen;

    [ObservableProperty]
    private bool showArchiveProtection;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ArchiveDateText))]
    private DateTime? archiveDateF;

    public string ArchiveDateText => ArchiveDateF is { } date ? $"Записан {date:dd.MM.yyyy HH:mm:ss}" : string.Empty;
    public string ArchiveProtectionAction => IsArchiveFrozen
        ? "Архив защищён · Снять защиту"
        : "Архив открыт для изменений · Защитить";
    public string PeriodActionText => IsArchiveFrozen
        ? "Архив защищён"
        : HasArchiveForSelectedPeriod ? "Выбрать действие" : "Рассчитать и сохранить";

    [RelayCommand]
    private async Task ToggleArchiveProtectionAsync()
    {
        if (IsBusy || !ShowArchiveProtection || !HasArchiveForSelectedPeriod || SelectedPeriod != Period()) return;
        IsBusy = true;
        try
        {
            var period = Period();
            var frozen = await SendRequestAsync<SetArchiveFrozenRequest, bool>(new(period, !IsArchiveFrozen));
            if (period != Period()) return;
            IsArchiveFrozen = frozen;
            Message = frozen ? "Архив защищён от изменений." : "Защита снята. Доступен расчёт с сохранением.";
        }
        catch (Exception ex) { Message = $"Не удалось изменить защиту архива. {ex.Message}"; }
        finally { IsBusy = false; }
    }

    [RelayCommand(CanExecute = nameof(CanCalculateAndSave))]
    private Task CalculateAndSaveAsync() => CanCalculateAndSave() ? LoadPeriodAsync(publish: true) : Task.CompletedTask;

    private bool CanCalculateAndSave() => !IsBusy && !IsArchiveFrozen;

    private async Task LoadPeriodAsync(bool publish)
    {
        if (IsBusy) return;
        periodLoadPending = false;
        IsBusy = true;
        SteampowerLoadPeriodResult? loadResult = null;
        try
        {
            var today = DateTime.Today;
            var period = ReportPeriod.Resolve(SelectedDate, SelectedChoice, today);
            if (!period.IsCompleted(today))
            {
                const string reason = "Расчётный период ещё не завершён. Выберите завершённый период.";
                Message = publish ? WorkflowCoordinator.FormatFailure(reason) : reason;
                return;
            }
            isSyncingPeriodSelection = true;
            try
            {
                SelectedDate = period.Date;
                SelectedChoice = period.Choice;
            }
            finally { isSyncingPeriodSelection = false; }

            Message = "Проверка доступности серверов и подключений к базам данных...";
            var available = await UpdateDatabaseAvailabilityAsync();
            if (!available)
            {
                if (publish) Message = WorkflowCoordinator.FormatFailure(Message);
                return;
            }

            if (!unifiedWorkspace)
                await PortWorkspace.RefreshCommand.ExecuteAsync(null);

            var precheck = await SendRequestAsync<SteampowerPeriodPrecheckRequest, SteampowerPeriodPrecheckResult>(new SteampowerPeriodPrecheckRequest(period));
            if (period != Period()) return;

            SetArchiveAvailability(precheck.HasArchiveInDatabase, precheck.IsFrozen, precheck.DateF);
            if (publish && precheck.IsFrozen)
            {
                Message = WorkflowCoordinator.FormatFailure("архив защищён. Снимите защиту перед пересчётом.");
                return;
            }

            if (!publish && (!precheck.HasArchiveInDatabase || !precheck.IsFrozen))
            {
                SelectedNode = null;
                loadResult = new SteampowerLoadPeriodResult
                {
                    Period = period,
                    HasArchive = precheck.HasArchiveInDatabase,
                    SummaryMessage = precheck.HasArchiveInDatabase
                        ? "Архив найден. Выберите действие для периода."
                        : "Архива нет. Доступен расчёт по текущей структуре."
                };
            }
            else
            {
                loadResult = await SendRequestAsync<SteampowerLoadPeriodRequest, SteampowerLoadPeriodResult?>(
                    new SteampowerLoadPeriodRequest(period, precheck, publish, unifiedWorkspace));
            }
            if (loadResult is null)
                return;

            if (period != Period()) return;
            ApplyCalculationResult(loadResult, publish);
            try { await RefreshInputWorkspaceAsync(period); }
            catch (Exception exception) { Message = $"{loadResult.SummaryMessage} Не удалось загрузить ввод данных: {exception.Message}"; }
        }
        catch (Exception exception)
        {
            Message = loadResult is not null && publish
                ? $"{loadResult.SummaryMessage} Не удалось обновить экран: {exception.Message}"
                : publish ? WorkflowCoordinator.FormatFailure(exception.Message) : $"Ошибка открытия архива: {exception.Message}";
        }
        finally { IsBusy = false; }
    }

    private int inputRefreshVersion;

    internal async Task RefreshInputWorkspaceAsync(ReportPeriod period)
    {
        var version = Interlocked.Increment(ref inputRefreshVersion);
        var result = await SendRequestAsync<LoadInputWorkspaceRequest, InputWorkspace>(new LoadInputWorkspaceRequest(period));
        if (version != Volatile.Read(ref inputRefreshVersion) || SelectedPeriod != period) return;
        var nodes = result.Points.Select(ClientMapper.ToWorkspaceModel)
            .Select(model => new WorkspaceNodeViewModel(model)).ToList();
        if (result.Audit.ArchiveFound)
            PointsViewModel.BindAuditRows(nodes, result.Audit, false);
        else
        {
            foreach (var node in nodes)
                node.AuditRows = [new(node.Id, node.Name, "Архив", "нет архива", "есть сейчас", true)];
        }
        if (InputNodes.Count == nodes.Count && InputNodes.Select(n => n.Id).SequenceEqual(nodes.Select(n => n.Id)))
        {
            for (var i = 0; i < nodes.Count; i++)
                if (!InputNodes[i].IsSavingReading) InputNodes[i].ApplyInputSnapshot(nodes[i]);
            Summary.RefreshInputAudit();
        }
        else InputNodes = nodes;
    }

    private void ApplyCalculationResult(SteampowerLoadPeriodResult result, bool publish)
    {
        var dailyMeasurements = result.DailyMeasurements.Select(model => new DailyMeasurementViewModel(model)).ToList();
        Message = "Формирование узлов рабочего пространства...";
        var tree = WorkspaceTreeBuilder.Build(result.RawWorkspace);
        var status = $"{result.Period.Label}: {result.Period.Date:yyyy-MM-dd} | строк: {tree.AllNodes.Count} | итоги: {tree.TotalNodes.Count}";
        if (result.Differences > 0 || result.Warnings > 0)
            status += $" | расхождений: {result.Differences} (из них по учёту точек: {result.PointChanges}) | предупреждений: {result.Warnings}";

        if (result.SaveNewArchive && result.Audit is { ArchiveFound: true })
            status += " | сверка с архивом до замены";
        var calculationRequested = publish && result.StructureChoice != CalculationStructureChoice.StoredArchive;
        if (calculationRequested && !result.SaveNewArchive)
            status += " | расчёт без сохранения";
        SetArchiveAvailability(result.HasArchive, result.IsFrozen, result.DateF);
        Message = "Подготовка наборов данных для представлений...";
        AllNodes = tree.AllNodes;
        LoadUnifiedTree(result.UnifiedWorkspace, tree.PointNodes, result.Audit,
            result.HasArchive, calculationRequested, result.SaveNewArchive);
        if (result.UnifiedWorkspace.Count == 0 && result.StructureChoice != CalculationStructureChoice.StoredArchive)
            UnifiedStatus = result.SummaryMessage;
        PointNodes = tree.PointNodes;
        ReportNodes = tree.ReportNodes;
        TotalNodes = tree.TotalNodes;
        InputNodes = [];
        PointOptions = tree.PointOptions;
        DailyMeasurements = dailyMeasurements;
        UpdateSelectedDailyMeasurements();
        Message = "Загрузка и формирование шаблонов...";
        Templates.Load(result.Templates, unifiedWorkspace, result.Audit, result.SaveNewArchive);
        SelectedPeriod = result.Period;
        Status = status;
        SelectedTabIndex = (int)(unifiedWorkspace ? WorkspaceTab.UnifiedBalance : WorkspaceTab.Calculation);
        Message = result.SummaryMessage;
        CalculationResultApplied?.Invoke(this, EventArgs.Empty);
    }
    private bool CanRefresh() => !IsBusy
        && (SelectedTab != WorkspaceTab.Ports || PortWorkspace.RefreshCommand.CanExecute(null));

    partial void OnSelectedDateChanged(DateTime value) => OnPeriodSelectionChanged();

    partial void OnSelectedChoiceChanged(ArchivePeriod value) => OnPeriodSelectionChanged();

    private void OnPeriodSelectionChanged()
    {
        if (isSyncingPeriodSelection) return;
        SetArchiveAvailability(false);
        periodLoadPending = hasAttemptedInitialLoad;
        if (periodLoadPending && !IsBusy)
            _ = LoadChangedPeriodAsync();
    }

    private async Task LoadChangedPeriodAsync()
    {
        await Task.Yield();
        if (periodLoadPending && !IsBusy)
            await LoadPeriodAsync(publish: false);
    }

    partial void OnSelectedMainSectionIndexChanged(int value)
    {
        OnPropertyChanged(nameof(IsMonitoringSectionSelected));
        OnPropertyChanged(nameof(IsCalculationSectionSelected));
        OnPropertyChanged(nameof(ActiveWorkspace));
        if (isSyncingNavigationSelection)
            return;

        var tab = value switch
        {
            0 => WorkspaceTab.Ports,
            1 when !unifiedWorkspace => (WorkspaceTab)SelectedCalculationSectionIndex,
            1 => SelectedCalculationSectionIndex switch
            {
                1 => WorkspaceTab.Templates,
                2 => WorkspaceTab.Input,
                3 => WorkspaceTab.Points,
                _ => WorkspaceTab.UnifiedBalance
            },
            _ => (WorkspaceTab?)null
        };

        if (tab.HasValue)
            SelectedTabIndex = (int)tab.Value;
    }

    partial void OnSelectedCalculationSectionIndexChanged(int value)
    {
        if (!unifiedWorkspace || isSyncingNavigationSelection || SelectedMainSectionIndex != 1)
            return;

        SelectedTabIndex = (int)(value switch
        {
            1 => WorkspaceTab.Templates,
            2 => WorkspaceTab.Input,
            3 => WorkspaceTab.Points,
            _ => WorkspaceTab.UnifiedBalance
        });
    }

    partial void OnSelectedTabIndexChanged(int value)
    {
        isSyncingNavigationSelection = true;
        try
        {
            if (SelectedTab == WorkspaceTab.Ports)
            {
                SelectedMainSectionIndex = 0;
            }
            else
            {
                SelectedMainSectionIndex = 1;
                SelectedCalculationSectionIndex = !unifiedWorkspace ? value : SelectedTab switch
                {
                    WorkspaceTab.Templates => 1,
                    WorkspaceTab.Input => 2,
                    WorkspaceTab.Points => 3,
                    _ => 0
                };
            }
        }
        finally
        {
            isSyncingNavigationSelection = false;
        }

        RefreshCommand.NotifyCanExecuteChanged();
        if (SelectedTab == WorkspaceTab.Ports && !IsBusy)
        {
            PortWorkspace.CheckAvailabilityCommand.Execute(null);
            TryLoadPortWorkspaceOnce();
        }
    }

    partial void OnIsBusyChanged(bool value)
    {
        if (value) return;
        TryLoadPortWorkspaceOnce();
        if (periodLoadPending)
            _ = LoadChangedPeriodAsync();
    }

    private void TryLoadPortWorkspaceOnce()
    {
        if (!unifiedWorkspace || SelectedTab != WorkspaceTab.Ports || hasAttemptedInitialPortLoad
            || IsBusy || PortWorkspace.IsBusy)
            return;

        hasAttemptedInitialPortLoad = true;
        _ = LoadPortWorkspaceAsync();
    }

    private async Task LoadPortWorkspaceAsync()
    {
        await PortWorkspace.RefreshCommand.ExecuteAsync(null);
        PortWorkspace.CheckAvailabilityCommand.Execute(null);
    }
    private void SetArchiveAvailability(bool available, bool frozen = false, DateTime? dateF = null)
    {
        HasArchiveForSelectedPeriod = available;
        ShowArchiveProtection = available;
        IsArchiveFrozen = available && frozen;
        ArchiveDateF = available ? dateF : null;
    }

    [RelayCommand(CanExecute = nameof(CanRefresh))]
    private async Task CheckDatabaseAvailabilityAsync()
    {
        IsBusy = true;
        Message = "Проверка сетевой доступности и подключений к базам данных...";
        try
        {
            await UpdateDatabaseAvailabilityAsync();
        }
        catch (Exception exception)
        {
            Message = $"Ошибка проверки подключения к базам данных: {exception.Message}";
        }
        finally { IsBusy = false; }
    }

    private async Task<bool> UpdateDatabaseAvailabilityAsync()
    {
        DatabaseAvailability = await SendRequestAsync<CheckDatabaseAvailabilityRequest, IReadOnlyList<DatabaseAvailabilityDto>>(new CheckDatabaseAvailabilityRequest());
        var unavailableDatabases = DatabaseAvailability
            .Where(database => !database.IsConnectionAvailable)
            .Select(database => $"{database.Name} ({database.Endpoint}): {database.ConnectionStatusText}")
            .ToList();
        if (DatabaseAvailability.Count == 2 && unavailableDatabases.Count == 0)
        {
            Message = "Подключения к серверам баз данных доступны.";
            return true;
        }

        if (DatabaseAvailability.Count != 2)
            unavailableDatabases.Add($"Получены статусы {DatabaseAvailability.Count} из 2 баз данных.");

        Message = $"Расчёт остановлен: {string.Join("; ", unavailableDatabases)}.";
        return false;
    }

    internal Task<bool> SaveInputAsync(SteampowerSaveInputRequest request) =>
        SendRequestAsync<SteampowerSaveInputRequest, bool>(request);

    public Task MoveNodeAsync(NodeViewModel node, NodeViewModel newParent) =>
        Templates.MoveNodeAsync(node, newParent);
    internal ICalculationWorkflowDialogService CalculationWorkflowDialogService => calculationWorkflowDialogService;
    internal ReportPeriod Period() => ReportPeriod.Resolve(SelectedDate, SelectedChoice, DateTime.Today);
    internal async Task RunBusy(Func<Task> action, string message) { IsBusy = true; try { await action(); Status = message; } finally { IsBusy = false; } }
}
