using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using CommunityToolkit.Mvvm.Messaging.Messages;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Clients.Common.Services;
using EnergyGate.Clients.Common.Messages.Steampower;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;
using System.Windows.Input;

namespace EnergyGate.Clients.Common.ViewModels.Steampower;

public partial class SteampowerViewModel : ObservableObject,
    IRecipient<SteampowerNodeSelectedMessage>,
    IRecipient<SteampowerWorkflowProgressMessage>
{
    private readonly IMessenger messenger;
    private readonly IPointStateAuditDialogService pointStateAuditDialogService;
    private readonly ICalculationWorkflowDialogService calculationWorkflowDialogService;
    private bool hasAttemptedInitialLoad;
    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(RefreshCommand))] [NotifyCanExecuteChangedFor(nameof(SaveCommand))] [NotifyCanExecuteChangedFor(nameof(SaveInputCommand))] [NotifyCanExecuteChangedFor(nameof(PrintSelectedTabCommand))] [NotifyCanExecuteChangedFor(nameof(ExportSelectedTabCommand))] [NotifyCanExecuteChangedFor(nameof(DeleteArchiveTreeToolbarCommand))] private bool isBusy;
    [ObservableProperty] private string status = "Готово";
    [ObservableProperty] private string message = "Готово";
    [ObservableProperty] private DateTime selectedDate;
    [ObservableProperty] private ArchivePeriod selectedChoice = ArchivePeriod.Monthly;
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ToggleActiveTreeCommand))]
    [NotifyCanExecuteChangedFor(nameof(PrintSelectedTabCommand))]
    [NotifyCanExecuteChangedFor(nameof(ExportSelectedTabCommand))]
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
    public ICommand EditTemplateNodeCommand => Templates.EditTemplateNodeCommand;

    [RelayCommand(CanExecute = nameof(CanPrintSelectedTab))]
    private void PrintSelectedTab()
    {
        switch (SelectedTabIndex)
        {
            case 0: Calculation.PreviewReportCommand.Execute(null); break;
            case 1: SppReport.PreviewReportCommand.Execute(null); break;
            case 2: Summary.PreviewTotalsCommand.Execute(null); break;
            case 3: Points.PreviewPointsCommand.Execute(null); break;
            case 4: Summary.PreviewInputCommand.Execute(null); break;
            case 5: Templates.PreviewSelectedTemplateCommand.Execute(null); break;
        }
    }

    [RelayCommand(CanExecute = nameof(CanExportSelectedTab))]
    private void ExportSelectedTab()
    {
        switch (SelectedTabIndex)
        {
            case 0: Calculation.ExportExcelCommand.Execute(null); break;
            case 1: SppReport.ExportExcelCommand.Execute(null); break;
            case 2: Summary.ExportTotalsCommand.Execute(null); break;
            case 3: Points.ExportExcelCommand.Execute(null); break;
            case 4: Summary.ExportInputCommand.Execute(null); break;
            case 5: Templates.ExportSelectedTemplateCommand.Execute(null); break;
        }
    }

    private bool CanPrintSelectedTab() => SelectedTabIndex is >= 0 and <= 4
        || SelectedTabIndex == 5 && Templates.PreviewSelectedTemplateCommand.CanExecute(null);
    private bool CanExportSelectedTab() => SelectedTabIndex is >= 0 and <= 4
        || SelectedTabIndex == 5 && Templates.ExportSelectedTemplateCommand.CanExecute(null);

    [RelayCommand(CanExecute = nameof(CanToggleActiveTree))]
    private void ToggleActiveTree()
    {
        switch (SelectedTabIndex)
        {
            case 0: Calculation.ToggleTreeExpansion(); break;
            case 1: SppReport.ToggleTreeExpansion(); break;
            case 2: Summary.ToggleTreeExpansion(); break;
            case 5: Templates.ToggleTreeExpansion(); break;
        }
    }

    private bool CanToggleActiveTree() => SelectedTabIndex is 0 or 1 or 2 or 5;

    [RelayCommand(CanExecute = nameof(CanDeleteArchiveTreeFromToolbar))]
    private void DeleteArchiveTreeToolbar() => Calculation.DeleteArchiveTreeCommand.Execute(null);

    private bool CanDeleteArchiveTreeFromToolbar() =>
        SelectedTabIndex == 0 && Calculation.DeleteArchiveTreeCommand.CanExecute(null);

    internal void RefreshArchiveToolbarCommandState() =>
        DeleteArchiveTreeToolbarCommand.NotifyCanExecuteChanged();

    public SteampowerViewModel(ISteampowerUiServices uiServices, IMessenger? messenger = null)
    {
        this.messenger = messenger ?? WeakReferenceMessenger.Default;
        pointStateAuditDialogService = uiServices;
        calculationWorkflowDialogService = uiServices;
        this.messenger.RegisterAll(this);
        var period = ReportPeriod.Current(DateTime.Today);
        selectedDate = period.Date;
        selectedChoice = period.Choice;
        selectedPeriod = period;
        Calculation = new(this, uiServices, uiServices, uiServices, uiServices, uiServices);
        SppReport = new(this, uiServices, uiServices, uiServices, uiServices);
        Points = new(this, uiServices, uiServices, uiServices);
        Templates = new(this, uiServices, uiServices, uiServices, uiServices);
        Summary = new(this, uiServices, uiServices, uiServices);
    }

    internal async Task<TResponse> SendRequestAsync<TResponse>(AsyncRequestMessage<TResponse> request)
    {
        CommunityToolkit.Mvvm.Messaging.IMessengerExtensions.Send(messenger, (dynamic)request);
        if (!request.HasReceivedResponse)
            throw new InvalidOperationException($"Обработчик {request.GetType().Name} не зарегистрирован в шине сообщений.");
        return await request.Response;
    }

    public void Receive(SteampowerNodeSelectedMessage message) => SelectedNode = message.Node;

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
        SelectedDailyMeasurements = value is WorkspaceNodeViewModel workspace ? DailyMeasurements.Where(item => item.DeviceId == workspace.Id).ToList() : [];
        PrintSelectedTabCommand.NotifyCanExecuteChanged();
        ExportSelectedTabCommand.NotifyCanExecuteChanged();
    }
    [RelayCommand]
    private Task LoadAsync()
    {
        if (hasAttemptedInitialLoad)
            return Task.CompletedTask;

        hasAttemptedInitialLoad = true;
        return RefreshCoreAsync(forceReload: false);
    }

    [RelayCommand(CanExecute = nameof(CanRefresh))]
    private Task RefreshAsync() => RefreshCoreAsync(forceReload: true);

    [RelayCommand(CanExecute = nameof(CanRefresh))]
    private async Task AuditPointStateAsync()
    {
        IsBusy = true;
        Message = "Сверка состояния точек архива с текущими данными...";
        try
        {
            var period = Period();
            var report = await SendRequestAsync(new SteampowerAuditPointStateRequest(period));
            SetArchiveAvailability(report.ArchiveFound);
            pointStateAuditDialogService.Show(report);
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
        try
        {
            Message = "Проверка доступности серверов и подключений к базам данных...";
            if (!await UpdateDatabaseAvailabilityAsync())
                return;

            var period = ReportPeriod.Resolve(SelectedDate, SelectedChoice, DateTime.Today);
            SelectedChoice = period.Choice;

            var result = await SendRequestAsync(new SteampowerLoadPeriodRequest(period, forceReload));
            if (result is null)
                return;

            ApplyCalculationResult(result);
        }
        catch (Exception exception)
        {
            Message = $"Ошибка проверки подключения или запуска формирования расчёта: {exception.Message}";
        }
        finally { IsBusy = false; }
    }

    private void ApplyCalculationResult(SteampowerLoadPeriodResult result)
    {
        try
        {
            SetArchiveAvailability(result.HasArchive);
            var dailyMeasurements = result.DailyMeasurements.Select(model => new DailyMeasurementViewModel(model)).ToList();
            Message = "Формирование узлов рабочего пространства...";
            var tree = WorkspaceTreeBuilder.Build(result.RawWorkspace);
            Message = "Подготовка наборов данных для представлений...";
            AllNodes = tree.AllNodes;
            Calculation.RefreshGridRows();
            PointNodes = tree.PointNodes;
            ReportNodes = tree.ReportNodes;
            TotalNodes = tree.TotalNodes;
            InputNodes = tree.InputNodes;
            PointOptions = tree.PointOptions;
            DailyMeasurements = dailyMeasurements;
            SelectedDailyMeasurements = SelectedNode is WorkspaceNodeViewModel selected
                ? dailyMeasurements.Where(item => item.DeviceId == selected.Id).ToList()
                : [];
            Message = "Загрузка и формирование шаблонов...";
            Templates.Load(result.Templates);
            SelectedPeriod = result.Period;
            Status = $"{result.Period.Label}: {result.Period.Date:yyyy-MM-dd} | строк: {tree.AllNodes.Count} | итоги: {tree.TotalNodes.Count} | ввод: {tree.InputNodes.Count}";
            SelectedTabIndex = 0;
            Message = result.SummaryMessage;
            if (result.HasDifferences || result.Warnings > 0)
                Status += $" | сверка: {result.Differences} расхождений (Accounting точек: {result.PointChanges}), {result.Warnings} предупреждений";
        }
        catch (Exception exception)
        {
            Message = result.DeletedArchiveRows.HasValue && !result.PeriodCacheCleared
                ? $"Архив удалён из базы ({result.DeletedArchiveRows} строк), но кеш не очищен: {exception.Message}"
                : $"Ошибка формирования расчёта: {exception.Message}";
        }
    }
    private bool CanRefresh() => !IsBusy;

    partial void OnSelectedDateChanged(DateTime value) => SetArchiveAvailability(false);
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
        DatabaseAvailability = await SendRequestAsync(new CheckDatabaseAvailabilityRequest());
        var unavailableDatabases = DatabaseAvailability
            .Where(database => !database.IsConnectionAvailable)
            .Select(database => $"{database.Name} ({database.Endpoint}): {database.ConnectionStatusText}")
            .ToList();
        if (unavailableDatabases.Count == 0)
        {
            Message = "Подключения к серверам баз данных доступны.";
            return true;
        }

        Message = $"Загрузка остановлена: нет подключения к {string.Join("; ", unavailableDatabases)}. Повторите запуск кнопкой формирования расчёта.";
        return false;
    }

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        if (SelectedNode is not null)
            await RunBusy(() => SendRequestAsync(new SteampowerSaveNodeRequest(SelectedNode.Model, Period())), $"Сохранено: {SelectedNode.Name}");
    }

    private bool CanSave() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanSaveInput))]
    private async Task SaveInputAsync()
    {
        if (SelectedNode is not WorkspaceNodeViewModel node || node.Accounting is null) return;
        await RunBusy(() => SendRequestAsync(new SteampowerSaveInputRequest(node.Id, ResolveInputDate(), node.Accounting.Value, node.Data)), $"Показание сохранено: {node.Name}");
    }

    private bool CanSaveInput() => SelectedNode is WorkspaceNodeViewModel { Type: ObjectType.Point } && !IsBusy;
    public Task MoveNodeAsync(NodeViewModel node, NodeViewModel newParent) =>
        Templates.MoveNodeAsync(node, newParent);
    internal ICalculationWorkflowDialogService CalculationWorkflowDialogService => calculationWorkflowDialogService;
    internal ReportPeriod Period() => ReportPeriod.Resolve(SelectedDate, SelectedChoice, DateTime.Today);
    private DateTime ResolveInputDate() { var p = Period(); return p.Choice switch { ArchivePeriod.FirstDecade => new(p.Date.Year, p.Date.Month, 1), ArchivePeriod.SecondDecade => new(p.Date.Year, p.Date.Month, 11), _ => new(p.Date.Year, p.Date.Month, 21) }; }
    internal async Task RunBusy(Func<Task> action, string message) { IsBusy = true; try { await action(); Status = message; } finally { IsBusy = false; } }
}
