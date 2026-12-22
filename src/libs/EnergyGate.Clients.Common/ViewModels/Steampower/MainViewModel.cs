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
    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(RefreshCommand))] [NotifyCanExecuteChangedFor(nameof(ExportSelectedTabCommand))] private bool isBusy;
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
    [ObservableProperty] private bool hasArchiveForSelectedPeriod;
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
        return RefreshCoreAsync();
    }

    [RelayCommand(CanExecute = nameof(CanRefresh))]
    private async Task RefreshAsync()
    {
        if (SelectedTab == WorkspaceTab.Ports)
        {
            await PortWorkspace.RefreshCommand.ExecuteAsync(null);
            PortWorkspace.CheckAvailabilityCommand.Execute(null);
            return;
        }

        await RefreshCoreAsync();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ArchiveProtectionAction))]
    private bool isArchiveFrozen;

    [ObservableProperty]
    private bool showArchiveProtection;

    public string ArchiveProtectionAction => IsArchiveFrozen ? "Архив защищён · Снять защиту" : "Защитить архив";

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
            Message = frozen ? "Архив защищён от изменений." : "Защита снята. Для пересчёта обновите расчёт.";
        }
        catch (Exception ex) { Message = $"Не удалось изменить защиту архива. {ex.Message}"; }
        finally { IsBusy = false; }
    }

    private async Task RefreshCoreAsync()
    {
        IsBusy = true;
        SteampowerLoadPeriodResult? loadResult = null;
        try
        {
            var today = DateTime.Today;
            var period = ReportPeriod.Resolve(SelectedDate, SelectedChoice, today);
            if (!period.IsCompleted(today))
            {
                Message = "Расчётный период ещё не завершён. Выберите завершённый период.";
                return;
            }
            SelectedDate = period.Date;
            SelectedChoice = period.Choice;

            Message = "Проверка доступности серверов и подключений к базам данных...";
            var available = await UpdateDatabaseAvailabilityAsync();
            if (!available)
                return;

            if (!unifiedWorkspace)
                await PortWorkspace.RefreshCommand.ExecuteAsync(null);

            var precheck = await SendRequestAsync<SteampowerPeriodPrecheckRequest, SteampowerPeriodPrecheckResult>(new SteampowerPeriodPrecheckRequest(period));
            loadResult = await SendRequestAsync<SteampowerLoadPeriodRequest, SteampowerLoadPeriodResult?>(new SteampowerLoadPeriodRequest(period, precheck));
            if (loadResult is null)
                return;

            IsArchiveFrozen = precheck.IsFrozen;
            ApplyCalculationResult(loadResult);
            ShowArchiveProtection = loadResult.HasArchive && (loadResult.SaveNewArchive ||
                loadResult.StructureChoice == CalculationStructureChoice.StoredArchive);
            try { await RefreshInputWorkspaceAsync(period); }
            catch (Exception exception) { Message = $"Не удалось загрузить ввод данных: {exception.Message}"; }
        }
        catch (Exception exception)
        {
            Message = loadResult is null
                ? $"Ошибка проверки подключения или запуска формирования расчёта: {exception.Message}"
                : $"Ошибка формирования расчёта: {exception.Message}";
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

    private void ApplyCalculationResult(SteampowerLoadPeriodResult result)
    {
        var dailyMeasurements = result.DailyMeasurements.Select(model => new DailyMeasurementViewModel(model)).ToList();
        Message = "Формирование узлов рабочего пространства...";
        var tree = WorkspaceTreeBuilder.Build(result.RawWorkspace);
        var status = $"{result.Period.Label}: {result.Period.Date:yyyy-MM-dd} | строк: {tree.AllNodes.Count} | итоги: {tree.TotalNodes.Count}";
        if (result.Differences > 0 || result.Warnings > 0)
            status += $" | расхождений: {result.Differences} (из них по учёту точек: {result.PointChanges}) | предупреждений: {result.Warnings}";

        if (result.SaveNewArchive && result.Audit is { ArchiveFound: true })
            status += " | сверка с архивом до замены";
        SetArchiveAvailability(result.HasArchive);
        Message = "Подготовка наборов данных для представлений...";
        AllNodes = tree.AllNodes;
        LoadUnifiedTree(result.RawWorkspace, tree.PointNodes, result.Audit, result.SaveNewArchive);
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

    partial void OnSelectedDateChanged(DateTime value)
    {         SetArchiveAvailability(false);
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
        if (!value)
            TryLoadPortWorkspaceOnce();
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
    partial void OnSelectedChoiceChanged(ArchivePeriod value) => SetArchiveAvailability(false);

    private void SetArchiveAvailability(bool available)
    {
        HasArchiveForSelectedPeriod = available;
        if (!available)
        {
            ShowArchiveProtection = false;
            IsArchiveFrozen = false;
        }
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
