using CommunityToolkit.Mvvm.ComponentModel;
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
    private readonly IPointStateAuditDialogService pointStateAuditDialogService;
    private readonly ICalculationWorkflowDialogService calculationWorkflowDialogService;
    internal IReportExportWorkflow? ReportExportWorkflow { get; }
    private bool hasAttemptedInitialLoad;
    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(RefreshCommand))] [NotifyCanExecuteChangedFor(nameof(SaveInputCommand))] [NotifyCanExecuteChangedFor(nameof(PrintSelectedTabCommand))] [NotifyCanExecuteChangedFor(nameof(ExportSelectedTabCommand))] [NotifyCanExecuteChangedFor(nameof(SaveArchiveTreeToolbarCommand))] [NotifyCanExecuteChangedFor(nameof(DeleteArchiveTreeToolbarCommand))] private bool isBusy;
    [ObservableProperty] private string status = "Готово";
    [ObservableProperty] private string message = "Готово";
    [ObservableProperty] private DateTime selectedDate;
    
    private WorkspaceTab SelectedTab => (WorkspaceTab)SelectedTabIndex;
    public bool IsCalculationTabSelected => SelectedTab == WorkspaceTab.Calculation;
    public string RefreshButtonToolTip => SelectedTab == WorkspaceTab.Ports
        ? "Обновить список портов и проверить доступность"
        : "Повторно проверить подключения и сформировать расчёт";
    public event EventHandler? CalculationResultApplied;
    [ObservableProperty] private ArchivePeriod selectedChoice = ArchivePeriod.Monthly;
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ToggleActiveTreeCommand))]
    [NotifyCanExecuteChangedFor(nameof(PrintSelectedTabCommand))]
    [NotifyCanExecuteChangedFor(nameof(ExportSelectedTabCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveArchiveTreeToolbarCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeleteArchiveTreeToolbarCommand))]
    private int selectedTabIndex;
    [ObservableProperty] private ReportPeriod? selectedPeriod;
    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(DeleteArchiveTreeToolbarCommand))] private bool hasArchiveForSelectedPeriod;
    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(SaveInputCommand))] private NodeViewModel? selectedNode;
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
    public SppReportViewModel SppReport { get; }
    public PointsViewModel Points { get; }
    public TemplatesViewModel Templates { get; }
    public SummaryViewModel Summary { get; }
    public PortWorkspaceViewModel PortWorkspace { get; }
    public IRelayCommand EditTemplateNodeCommand => Templates.EditTemplateNodeCommand;

    /// <summary>Запускает предпросмотр отчета активной вкладки.</summary>
    [RelayCommand(CanExecute = nameof(CanPrintSelectedTab))]
    private void PrintSelectedTab()
    {
        switch (SelectedTab)
        {
            case WorkspaceTab.Calculation: Calculation.PreviewReportCommand.Execute(null); break;
            case WorkspaceTab.SppReport: SppReport.PreviewReportCommand.Execute(null); break;
            case WorkspaceTab.Totals: Summary.PreviewTotalsCommand.Execute(null); break;
            case WorkspaceTab.Points: Points.PreviewPointsCommand.Execute(null); break;
            case WorkspaceTab.Input: Summary.PreviewInputCommand.Execute(null); break;
            case WorkspaceTab.Templates: Templates.PreviewSelectedTemplateCommand.Execute(null); break;
        }
    }

    public void Receive(ServiceStatusItemMessage message)
    {
        Status = message.Item.ServiceStatus.ToString();
        Message = message.Item.Message;
    }

    /// <summary>Запускает экспорт данных активной вкладки.</summary>
    [RelayCommand(CanExecute = nameof(CanExportSelectedTab))]
    private void ExportSelectedTab()
    {
        switch (SelectedTab)
        {
            case WorkspaceTab.Calculation: Calculation.ExportExcelCommand.Execute(null); break;
            case WorkspaceTab.SppReport: SppReport.ExportExcelCommand.Execute(null); break;
            case WorkspaceTab.Totals: Summary.ExportTotalsCommand.Execute(null); break;
            case WorkspaceTab.Points: Points.ExportExcelCommand.Execute(null); break;
            case WorkspaceTab.Input: Summary.ExportInputCommand.Execute(null); break;
            case WorkspaceTab.Templates: Templates.ExportSelectedTemplateCommand.Execute(null); break;
        }
    }

    private bool CanPrintSelectedTab() => SelectedTab switch
    {
        WorkspaceTab.Calculation => Calculation.PreviewReportCommand.CanExecute(null),
        WorkspaceTab.SppReport => SppReport.PreviewReportCommand.CanExecute(null),
        WorkspaceTab.Totals => Summary.PreviewTotalsCommand.CanExecute(null),
        WorkspaceTab.Points => Points.PreviewPointsCommand.CanExecute(null),
        WorkspaceTab.Input => Summary.PreviewInputCommand.CanExecute(null),
        WorkspaceTab.Templates => Templates.PreviewSelectedTemplateCommand.CanExecute(null),
        _ => false
    };

    private bool CanExportSelectedTab() => SelectedTab switch
    {
        WorkspaceTab.Calculation => Calculation.ExportExcelCommand.CanExecute(null),
        WorkspaceTab.SppReport => SppReport.ExportExcelCommand.CanExecute(null),
        WorkspaceTab.Totals => Summary.ExportTotalsCommand.CanExecute(null),
        WorkspaceTab.Points => Points.ExportExcelCommand.CanExecute(null),
        WorkspaceTab.Input => Summary.ExportInputCommand.CanExecute(null),
        WorkspaceTab.Templates => Templates.ExportSelectedTemplateCommand.CanExecute(null),
        _ => false
    };

    [RelayCommand(CanExecute = nameof(CanToggleActiveTree))]
    private void ToggleActiveTree()
    {
        switch (SelectedTab)
        {
            case WorkspaceTab.Calculation: Calculation.ToggleTreeExpansion(); break;
            case WorkspaceTab.SppReport: SppReport.ToggleTreeExpansion(); break;
            case WorkspaceTab.Totals: Summary.ToggleTreeExpansion(); break;
            case WorkspaceTab.Templates: Templates.ToggleTreeExpansion(); break;
        }
    }

    private bool CanToggleActiveTree() => SelectedTab is WorkspaceTab.Calculation
        or WorkspaceTab.SppReport or WorkspaceTab.Totals or WorkspaceTab.Templates;

    [RelayCommand(CanExecute = nameof(CanDeleteArchiveTreeFromToolbar))]
    private void DeleteArchiveTreeToolbar() => Calculation.DeleteArchiveTreeCommand.Execute(null);

    [RelayCommand(CanExecute = nameof(CanSaveArchiveTreeFromToolbar))]
    private void SaveArchiveTreeToolbar() => Calculation.SaveArchiveTreeCommand.Execute(null);

    private bool CanSaveArchiveTreeFromToolbar() =>
        Calculation.SaveArchiveTreeCommand.CanExecute(null);

    private bool CanDeleteArchiveTreeFromToolbar() =>
        SelectedTab == WorkspaceTab.Calculation && Calculation.DeleteArchiveTreeCommand.CanExecute(null);

    internal void RefreshArchiveToolbarCommandState()
    {
        SaveArchiveTreeToolbarCommand.NotifyCanExecuteChanged();
        DeleteArchiveTreeToolbarCommand.NotifyCanExecuteChanged();
    }

    public MainViewModel(
        IUiServices uiServices,
        IConfiguration configuration,
        ILogger<PortWorkspaceViewModel> portWorkspaceLogger,
        PortSchemeViewModel portScheme,
        IReportExportWorkflow? reportExportWorkflow = null)
    {
        ValidateChartProvider(configuration["Charts:Provider"]);
        ReportExportWorkflow = reportExportWorkflow;
        this.messenger = WeakReferenceMessenger.Default;
        PortWorkspace = new PortWorkspaceViewModel(this.messenger, portWorkspaceLogger, portScheme);
        PortWorkspace.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(PortWorkspaceViewModel.IsBusy))
                RefreshCommand.NotifyCanExecuteChanged();
        };
        pointStateAuditDialogService = uiServices;
        calculationWorkflowDialogService = uiServices;
        this.messenger.RegisterAll(this);
        var period = ReportPeriod.Current(DateTime.Today);
        selectedDate = period.Date;
        selectedChoice = period.Choice;
        selectedPeriod = period;
        Calculation = new(this, uiServices, uiServices, uiServices, uiServices);
        SppReport = new(this, uiServices, uiServices, uiServices);
        Points = new(this, uiServices, uiServices, uiServices);
        Templates = new(this, uiServices, uiServices, uiServices, uiServices);
        Summary = new(this, uiServices, uiServices, uiServices);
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
        PrintSelectedTabCommand.NotifyCanExecuteChanged();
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
        return RefreshCoreAsync(forceReload: false);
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

        await RefreshCoreAsync(forceReload: true);
    }

    [RelayCommand(CanExecute = nameof(CanRefresh))]
    private async Task AuditPointStateAsync()
    {
        IsBusy = true;
        Message = "Сверка состояния точек архива с текущими данными...";
        try
        {
            var period = Period();
            var report = await SendRequestAsync<SteampowerAuditPointStateRequest, PointStateAuditReport>(new SteampowerAuditPointStateRequest(period));
            SetArchiveAvailability(report.ArchiveFound);
            await pointStateAuditDialogService.ShowAsync(report);
            var differences = report.Rows.Count(row => row.IsDifference);
            var warnings = report.Rows.Count - differences;
            Message = report.ArchiveFound
                ? $"Сверка точек завершена: расхождений {differences}, предупреждений {warnings}."
                : "Для выбранного периода архив не найден.";
        }
        catch (Exception exception)
        {
            Message = exception.Message;
        }
        finally { IsBusy = false; }
    }

    private async Task RefreshCoreAsync(bool forceReload)
    {
        IsBusy = true;
        SteampowerLoadPeriodResult? loadResult = null;
        try
        {
            Message = "Проверка доступности серверов и подключений к базам данных...";
            var available = await UpdateDatabaseAvailabilityAsync();
            if (!available)
                return;

            await PortWorkspace.RefreshCommand.ExecuteAsync(null);

            var period = ReportPeriod.Resolve(SelectedDate, SelectedChoice, DateTime.Today);
            SelectedChoice = period.Choice;

            var precheck = await SendRequestAsync<SteampowerPeriodPrecheckRequest, SteampowerPeriodPrecheckResult>(new SteampowerPeriodPrecheckRequest(period));
            loadResult = await SendRequestAsync<SteampowerLoadPeriodRequest, SteampowerLoadPeriodResult?>(new SteampowerLoadPeriodRequest(period, forceReload, precheck));
            if (loadResult is null)
                return;

            ApplyCalculationResult(loadResult);
        }
        catch (Exception exception)
        {
            Message = loadResult is null
                ? $"Ошибка проверки подключения или запуска формирования расчёта: {exception.Message}"
                : loadResult.DeletedArchiveRows.HasValue && !loadResult.PeriodCacheCleared
                    ? $"Архив удалён из базы ({loadResult.DeletedArchiveRows} строк), но кеш не очищен: {exception.Message}"
                    : $"Ошибка формирования расчёта: {exception.Message}";
        }
        finally { IsBusy = false; }
    }

    private void ApplyCalculationResult(SteampowerLoadPeriodResult result)
    {
        var dailyMeasurements = result.DailyMeasurements.Select(model => new DailyMeasurementViewModel(model)).ToList();
        Message = "Формирование узлов рабочего пространства...";
        var tree = WorkspaceTreeBuilder.Build(result.RawWorkspace);
        var status = $"{result.Period.Label}: {result.Period.Date:yyyy-MM-dd} | строк: {tree.AllNodes.Count} | итоги: {tree.TotalNodes.Count} | ввод: {tree.InputNodes.Count}";
        if (result.HasDifferences || result.Warnings > 0)
            status += $" | сверка: {result.Differences} расхождений (Accounting точек: {result.PointChanges}), {result.Warnings} предупреждений";

        SetArchiveAvailability(result.HasArchive);
        Message = "Подготовка наборов данных для представлений...";
        AllNodes = tree.AllNodes;
        PointNodes = tree.PointNodes;
        ReportNodes = tree.ReportNodes;
        TotalNodes = tree.TotalNodes;
        InputNodes = tree.InputNodes;
        PointOptions = tree.PointOptions;
        DailyMeasurements = dailyMeasurements;
        UpdateSelectedDailyMeasurements();
        Message = "Загрузка и формирование шаблонов...";
        Templates.Load(result.Templates);
        SelectedPeriod = result.Period;
        Status = status;
        SelectedTabIndex = (int)WorkspaceTab.Calculation;
        Message = result.SummaryMessage;
        CalculationResultApplied?.Invoke(this, EventArgs.Empty);
    }
    private bool CanRefresh() => !IsBusy
        && (SelectedTab != WorkspaceTab.Ports || PortWorkspace.RefreshCommand.CanExecute(null));

    partial void OnSelectedDateChanged(DateTime value)
    {         SetArchiveAvailability(false);
    }
    partial void OnSelectedTabIndexChanged(int value)
    {
        OnPropertyChanged(nameof(IsCalculationTabSelected));
        OnPropertyChanged(nameof(RefreshButtonToolTip));
        RefreshCommand.NotifyCanExecuteChanged();
        if (SelectedTab == WorkspaceTab.Ports && !IsBusy)
            PortWorkspace.CheckAvailabilityCommand.Execute(null);
    }
    partial void OnSelectedChoiceChanged(ArchivePeriod value) => SetArchiveAvailability(false);

    private void SetArchiveAvailability(bool available)
    {
        HasArchiveForSelectedPeriod = available;
        if (Calculation is not null)
            Calculation.RefreshArchiveCommandStates();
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

    [RelayCommand(CanExecute = nameof(CanSaveInput))]
    private async Task SaveInputAsync()
    {
        if (SelectedNode is not WorkspaceNodeViewModel node || node.Accounting is null) return;
        await RunBusy(() => SendRequestAsync<SteampowerSaveInputRequest, bool>(new SteampowerSaveInputRequest(node.Id, ResolveInputDate(), node.Accounting.Value, node.Data)), $"Показание сохранено: {node.Name}");
    }

    private bool CanSaveInput() => SelectedNode is WorkspaceNodeViewModel { Type: ObjectType.Point } && !IsBusy;
    public Task MoveNodeAsync(NodeViewModel node, NodeViewModel newParent) =>
        Templates.MoveNodeAsync(node, newParent);
    internal ICalculationWorkflowDialogService CalculationWorkflowDialogService => calculationWorkflowDialogService;
    internal ReportPeriod Period() => ReportPeriod.Resolve(SelectedDate, SelectedChoice, DateTime.Today);
    private DateTime ResolveInputDate() { var p = Period(); return p.Choice switch { ArchivePeriod.FirstDecade => new(p.Date.Year, p.Date.Month, 1), ArchivePeriod.SecondDecade => new(p.Date.Year, p.Date.Month, 11), _ => new(p.Date.Year, p.Date.Month, 21) }; }
    internal async Task RunBusy(Func<Task> action, string message) { IsBusy = true; try { await action(); Status = message; } finally { IsBusy = false; } }
}
