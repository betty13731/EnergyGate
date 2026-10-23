using System.ComponentModel;
using System.IO;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnergyGate.Common.Enums;
using EnergyGate.Clients.Common.Messages.Steampower;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Core.BusinessLogic.Steampower;
using EnergyGate.Clients.Common.Abstractions.Interfaces;

namespace EnergyGate.Clients.Common.ViewModels.Steampower;

public record NodeMoveRequest(NodeViewModel Node, NodeViewModel NewParent);

public abstract class WorkspaceViewModel : ObservableObject
{
    protected WorkspaceViewModel(SteampowerViewModel owner) { Owner = owner; owner.PropertyChanged += OwnerChanged; }
    public SteampowerViewModel Owner { get; }
    public NodeViewModel? SelectedNode { get => Owner.SelectedNode; set { if (Owner.SelectedNode == value) return; Owner.SelectedNode = value; OnPropertyChanged(); } }
    private void OwnerChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SteampowerViewModel.SelectedNode))
        {
            OnPropertyChanged(nameof(SelectedNode));
        }
        if (e.PropertyName is nameof(SteampowerViewModel.AllNodes))
        {
            if (this is CalculationViewModel calculation) calculation.RefreshGridRows();
        }
        if ((e.PropertyName is nameof(SteampowerViewModel.AllNodes)
                or nameof(SteampowerViewModel.IsBusy)
                or nameof(SteampowerViewModel.SelectedDate)
                or nameof(SteampowerViewModel.SelectedChoice)
                or nameof(SteampowerViewModel.SelectedPeriod))
            && this is CalculationViewModel calculationCommands)
            calculationCommands.RefreshArchiveCommandStates();
        if (e.PropertyName is nameof(SteampowerViewModel.PointNodes)) OnPropertyChanged(nameof(PointsViewModel.Rows));
        if (e.PropertyName is nameof(SteampowerViewModel.DailyMeasurements)) OnPropertyChanged(nameof(PointsViewModel.DailyRows));
        if (e.PropertyName is nameof(SteampowerViewModel.SelectedDailyMeasurements))
        {
            OnPropertyChanged(nameof(PointsViewModel.SelectedDailyRows));
            OnPropertyChanged(nameof(PointsViewModel.PeriodSummaryText));
            if (this is PointsViewModel points) points.RefreshChartData();
        }
        if (e.PropertyName is nameof(SteampowerViewModel.SelectedPeriod))
        {
            OnPropertyChanged(nameof(PointsViewModel.PeriodSummaryText));
            if (this is PointsViewModel points) points.RefreshChartData();
        }
        if (e.PropertyName is nameof(SteampowerViewModel.ReportNodes) && this is SppReportViewModel report) report.RefreshRows();
        if (e.PropertyName is nameof(SteampowerViewModel.TotalNodes) && this is SummaryViewModel summary)
        {
            summary.RefreshTotalRows();
            OnPropertyChanged(nameof(SummaryViewModel.TotalNodes));
        }
        if (e.PropertyName is nameof(SteampowerViewModel.InputNodes)) OnPropertyChanged(nameof(SummaryViewModel.InputNodes));
        if (e.PropertyName is nameof(SteampowerViewModel.PointOptions)) OnPropertyChanged(nameof(TemplatesViewModel.PointOptions));
        if (e.PropertyName == nameof(SteampowerViewModel.SelectedNode) && this is TemplatesViewModel selectedTemplates)
        {
            selectedTemplates.OnSelectionChanged();
            selectedTemplates.RefreshCommandStates();
        }
        if (e.PropertyName == nameof(SteampowerViewModel.IsBusy) && this is TemplatesViewModel busyTemplates) busyTemplates.RefreshCommandStates();
    }
}
public partial class CalculationViewModel : WorkspaceViewModel
{
    private readonly HashSet<NodeViewModel> observedNodes = [];
    private bool updatingExpansion;
    private readonly ISteampowerReportExportService excelExportService;
    private readonly IReportFileDialogService saveDialogService;
    private readonly IReportEmailService emailReportService;
    private readonly ICalculationWorkflowDialogService calculationWorkflowDialogService;
    private readonly ISteampowerReportPreviewService reportPreviewService;
    private IReadOnlyList<WorkspaceNodeViewModel> gridRows = [];
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendEmailCommand))]
    private string recipientEmail = string.Empty;

    public CalculationViewModel(SteampowerViewModel owner, ISteampowerReportExportService excelExportService, IReportFileDialogService saveDialogService, IReportEmailService emailReportService, ICalculationWorkflowDialogService calculationWorkflowDialogService, ISteampowerReportPreviewService reportPreviewService) : base(owner)
    {
        this.excelExportService = excelExportService;
        this.saveDialogService = saveDialogService;
        this.emailReportService = emailReportService;
        this.calculationWorkflowDialogService = calculationWorkflowDialogService;
        this.reportPreviewService = reportPreviewService;
    }

    [RelayCommand]
    private void PreviewReport() => reportPreviewService.ShowPreviewWithIcons("Расчёт баланса подстанции", ReportColumns, PrintRows);

    public IReadOnlyList<WorkspaceNodeViewModel> GridRows => gridRows;
    public IReadOnlyList<(string Header, double Width)> ReportColumns { get; } =
    [
        ("Содержание", 350), ("Код 1С", 75), ("ID/CA", 80), ("Учёт, кВт", 75),
        ("К-т", 50), ("+Учёт×К-т, кВт", 100), ("−Учёт×К-т, кВт", 100), ("Баланс, кВт", 90)
    ];
    public IReadOnlyList<IReadOnlyList<string>> ReportRows => GridRows.Select(node => (IReadOnlyList<string>)
    [
        $"{new string(' ', node.TreeLevel * 3)}{(node.CalculationIconSign switch { "+" => "+ ", "-" => "− ", "__" => "! ", _ => string.Empty })}{node.ArchivedPointDisplayName}",
        node.Code1C, node.TypeIdDisplay, Format(node.Ap), Format(node.CalculationCoefficient, "F2"),
        Format(node.ApPPlus), Format(node.ApPMinus), Format(node.BalP)
    ]).ToList();
    private IEnumerable<ReportPreviewRow> PrintRows => GridRows.Select(node => new ReportPreviewRow(
    [
        node.ArchivedPointDisplayName,
        node.Code1C, node.TypeIdDisplay, Format(node.Ap), Format(node.CalculationCoefficient, "F2"),
        Format(node.ApPPlus), Format(node.ApPMinus), Format(node.BalP)
    ], node.CalculationIconSign, node.IsExpanded, node.TreeLevel));

    [RelayCommand]
    private async Task ExportExcelAsync()
    {
        var path = saveDialogService.SelectFile("Расчёт баланса подстанции");
        if (path is not null)
            await Task.Run(() => excelExportService.ExportReport(path, "Расчёт подстанции", ReportColumns.Select(column => column.Header).ToArray(), ReportRows));
    }

    [RelayCommand(CanExecute = nameof(CanSaveArchiveTree))]
    private async Task SaveArchiveTreeAsync()
    {
        if (Owner.IsBusy || Owner.AllNodes.Count == 0) return;
        var period = Owner.Period();
        if (!IsLoadedPeriod(period))
        {
            Owner.Message = "Сначала сформируйте или загрузите расчёт выбранного периода.";
            return;
        }
        if (!calculationWorkflowDialogService.Confirm(
                "Сохранение расчёта в архив",
                $"Заменить строки arch_tree_schema за {period.Label} {period.Date:yyyy-MM-dd} текущим расчётом? Заголовок периода в archs останется без изменений.")) return;

        Owner.IsBusy = true;
        Owner.Message = "Сохранение строк расчёта в arch_tree_schema...";
        try
        {
            var nodes = Owner.AllNodes.Select(node => node.Model).OfType<WorkspaceNodeModel>().ToList();
            await Owner.SendRequestAsync(new SteampowerSaveArchiveTreeRequest(nodes, period));
            Owner.Status = $"Архив за {period.Label} {period.Date:yyyy-MM-dd} заменён: {nodes.Count} строк.";
            Owner.Message = "Сохранены только строки arch_tree_schema.";
        }
        catch (Exception exception)
        {
            Owner.Message = exception.Message;
        }
        finally { Owner.IsBusy = false; }
    }

    private bool CanSaveArchiveTree() =>
        !Owner.IsBusy && Owner.HasArchiveForSelectedPeriod && Owner.AllNodes.Count > 0 && IsLoadedPeriod(Owner.Period());

    private bool IsLoadedPeriod(ReportPeriod period) =>
        Owner.SelectedPeriod is { } loaded
        && loaded.Date.Date == period.Date.Date
        && loaded.Choice == period.Choice;

    [RelayCommand(CanExecute = nameof(CanDeleteArchiveTree))]
    private async Task DeleteArchiveTreeAsync()
    {
        if (Owner.IsBusy) return;
        var period = Owner.Period();
        if (!calculationWorkflowDialogService.Confirm(
                "Удаление расчёта из архива",
                $"Удалить архив и запись периода за {period.Label} {period.Date:yyyy-MM-dd}? Будут удалены строки arch_tree_schema и запись периода из archs.")) return;

        Owner.IsBusy = true;
        Owner.Message = "Удаление архива и записи периода...";
        try
        {
            var deleted = await Owner.SendRequestAsync(new SteampowerDeleteArchiveTreeRequest(period));
            Owner.Status = $"Удалено строк архива за {period.Label} {period.Date:yyyy-MM-dd}: {deleted}.";
            Owner.Message = "Строки arch_tree_schema и запись периода в archs удалены.";
            Owner.HasArchiveForSelectedPeriod = false;
            Owner.Calculation.RefreshArchiveCommandStates();
        }
        catch (Exception exception)
        {
            Owner.Message = exception.Message;
        }
        finally { Owner.IsBusy = false; }
    }

    private bool CanDeleteArchiveTree() => !Owner.IsBusy && Owner.HasArchiveForSelectedPeriod;

    internal void RefreshArchiveCommandStates()
    {
        SaveArchiveTreeCommand.NotifyCanExecuteChanged();
        DeleteArchiveTreeCommand.NotifyCanExecuteChanged();
        Owner.RefreshArchiveToolbarCommandState();
    }

    private static string Format(double? value, string format = "F0") =>
        SteampowerNumberFormat.Format(value, ParseDecimals(format));

    private static int ParseDecimals(string format) =>
        format.Length > 1 && int.TryParse(format.AsSpan(1), out var decimals) ? decimals : 0;

    [RelayCommand(CanExecute = nameof(CanSendEmail))]
    private async Task SendEmailAsync()
    {
        var path = Path.Combine(Path.GetTempPath(), $"steampower-balance-{Guid.NewGuid():N}.xlsx");
        try
        {
            await Task.Run(() => excelExportService.ExportReport(path, "Расчёт подстанции", ReportColumns.Select(column => column.Header).ToArray(), ReportRows));
            await emailReportService.SendAsync(RecipientEmail, "Расчёт баланса подстанции", path);
            Owner.Status = "Отчёт расчёта подстанции отправлен по email.";
        }
        catch (Exception exception)
        {
            Owner.Message = exception.Message;
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    private bool CanSendEmail() => !string.IsNullOrWhiteSpace(RecipientEmail) && ReportRows.Count > 0;

    internal void ToggleTreeExpansion()
    {
        var nodes = Owner.AllNodes.Where(node => node.DocId == DocumentType.BalanceTemplate).ToList();
        SetTreeExpansion(nodes.Any(node => node.HasChildren && !node.IsExpanded));
    }

    private void SetTreeExpansion(bool expanded)
    {
        var nodes = Owner.AllNodes.Where(node => node.DocId == DocumentType.BalanceTemplate).ToList();
        updatingExpansion = true;
        foreach (var node in nodes) node.IsExpanded = expanded;
        updatingExpansion = false;
        var nodeIds = nodes.Select(node => node.Id).ToHashSet();
        RebuildGridRows(nodes.Where(node => !nodeIds.Contains(node.ParentId)));
    }

    internal void RefreshGridRows()
    {
        foreach (var node in observedNodes) node.PropertyChanged -= NodeChanged;
        observedNodes.Clear();

        var calculationNodes = Owner.AllNodes.Where(node => node.DocId == DocumentType.BalanceTemplate).ToList();
        var calculationNodeIds = calculationNodes.Select(node => node.Id).ToHashSet();
        var roots = calculationNodes.Where(node => !calculationNodeIds.Contains(node.ParentId)).ToList();

        foreach (var root in roots)
            root.IsExpanded = true;

        foreach (var node in calculationNodes)
        {
            node.PropertyChanged += NodeChanged;
            observedNodes.Add(node);
        }

        RebuildGridRows(roots);
    }

    private void NodeChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (updatingExpansion) return;
        if (e.PropertyName == nameof(NodeViewModel.IsExpanded))
        {
            var calculationNodes = Owner.AllNodes.Where(node => node.DocId == DocumentType.BalanceTemplate).ToList();
            var calculationNodeIds = calculationNodes.Select(node => node.Id).ToHashSet();
            RebuildGridRows(calculationNodes.Where(node => !calculationNodeIds.Contains(node.ParentId)));
        }
    }

    private void RebuildGridRows(IEnumerable<WorkspaceNodeViewModel> roots)
    {
        gridRows = roots.SelectMany(node => FlattenVisible(node, 0)).ToList();
        OnPropertyChanged(nameof(GridRows));
        OnPropertyChanged(nameof(ReportRows));
        SendEmailCommand.NotifyCanExecuteChanged();
    }

    private static IEnumerable<WorkspaceNodeViewModel> FlattenVisible(WorkspaceNodeViewModel node, int level)
    {
        if (node.DocId != DocumentType.BalanceTemplate) yield break;
        node.SetTreeLevel(level);
        yield return node;
        if (!node.IsExpanded) yield break;
        foreach (var child in node.Children.OfType<WorkspaceNodeViewModel>().SelectMany(child => FlattenVisible(child, level + 1)))
            yield return child;
    }
}

public partial class SppReportViewModel : WorkspaceViewModel
{
    private readonly HashSet<NodeViewModel> observedNodes = [];
    private bool updatingExpansion;
    private readonly ISteampowerReportExportService excelExportService;
    private readonly IReportFileDialogService saveDialogService;
    private readonly IReportEmailService emailReportService;
    private readonly ISteampowerReportPreviewService reportPreviewService;
    private IReadOnlyList<WorkspaceNodeViewModel> rows = [];
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendEmailCommand))]
    private string recipientEmail = string.Empty;

    public SppReportViewModel(SteampowerViewModel owner, ISteampowerReportExportService excelExportService, IReportFileDialogService saveDialogService, IReportEmailService emailReportService, ISteampowerReportPreviewService reportPreviewService) : base(owner)
    {
        this.excelExportService = excelExportService;
        this.saveDialogService = saveDialogService;
        this.emailReportService = emailReportService;
        this.reportPreviewService = reportPreviewService;
    }

    [RelayCommand]
    private void PreviewReport() => reportPreviewService.ShowPreviewWithIcons("Отчёт СПП", ReportColumns, PrintRows);

    public IReadOnlyList<WorkspaceNodeViewModel> Rows => rows;
    public IReadOnlyList<(string Header, double Width)> ReportColumns { get; } =
    [
        ("Содержание", 400), ("ID/CA", 90), ("Код 1С", 80), ("кВт", 75), ("Итого, кВт", 85)
    ];
    public IReadOnlyList<IReadOnlyList<string>> ReportRows => Rows.Select(node => (IReadOnlyList<string>)
    [
        $"{new string(' ', node.TreeLevel * 3)}{(node.Sign switch { "+" => "+ ", "-" => "− ", "__" => "! ", _ => string.Empty })}{node.SppReportName}",
        node.TypeIdDisplay, node.SppReportCode1C, Format(node.SppDetailValue), Format(node.SppTotalValue)
    ]).ToList();
    private IEnumerable<ReportPreviewRow> PrintRows => Rows.Select(node => new ReportPreviewRow(
    [
        node.SppReportName,
        node.TypeIdDisplay, node.SppReportCode1C, Format(node.SppDetailValue), Format(node.SppTotalValue)
    ], node.Sign, node.IsExpanded, node.TreeLevel));

    [RelayCommand]
    private async Task ExportExcelAsync()
    {
        var path = saveDialogService.SelectFile("Отчёт СПП");
        if (path is not null)
            await Task.Run(() => excelExportService.ExportReport(path, "Отчёт СПП", ReportColumns.Select(column => column.Header).ToArray(), ReportRows));
    }

    private static string Format(double? value) =>
        SteampowerNumberFormat.Format(value, 0);

    [RelayCommand(CanExecute = nameof(CanSendEmail))]
    private async Task SendEmailAsync()
    {
        var path = Path.Combine(Path.GetTempPath(), $"steampower-spp-{Guid.NewGuid():N}.xlsx");
        try
        {
            await Task.Run(() => excelExportService.ExportReport(path, "Отчёт СПП", ReportColumns.Select(column => column.Header).ToArray(), ReportRows));
            await emailReportService.SendAsync(RecipientEmail, "Отчёт СПП", path);
            Owner.Status = "Отчёт СПП отправлен по email.";
        }
        catch (Exception exception)
        {
            Owner.Message = exception.Message;
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    private bool CanSendEmail() => !string.IsNullOrWhiteSpace(RecipientEmail) && ReportRows.Count > 0;

    internal void ToggleTreeExpansion()
    {
        var nodes = Owner.ReportNodes.ToList();
        SetTreeExpansion(nodes.Any(node => node.HasChildren && !node.IsExpanded));
    }

    private void SetTreeExpansion(bool expanded)
    {
        var nodes = Owner.ReportNodes.ToList();
        updatingExpansion = true;
        foreach (var node in nodes) node.IsExpanded = expanded;
        updatingExpansion = false;
        var nodeIds = nodes.Select(node => node.Id).ToHashSet();
        RebuildRows(nodes.Where(node => !nodeIds.Contains(node.ParentId)));
    }

    internal void RefreshRows()
    {
        foreach (var node in observedNodes) node.PropertyChanged -= NodeChanged;
        observedNodes.Clear();

        var reportNodes = Owner.ReportNodes.ToList();
        var reportIds = reportNodes.Select(node => node.Id).ToHashSet();
        var roots = reportNodes.Where(node => !reportIds.Contains(node.ParentId)).ToList();
        foreach (var node in reportNodes)
        {
            node.IsExpanded = true;
            node.PropertyChanged += NodeChanged;
            observedNodes.Add(node);
        }

        RebuildRows(roots);
    }

    private void NodeChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (updatingExpansion) return;
        if (e.PropertyName != nameof(NodeViewModel.IsExpanded)) return;
        var reportNodes = Owner.ReportNodes.ToList();
        var reportIds = reportNodes.Select(node => node.Id).ToHashSet();
        RebuildRows(reportNodes.Where(node => !reportIds.Contains(node.ParentId)));
    }

    private void RebuildRows(IEnumerable<WorkspaceNodeViewModel> roots)
    {
        rows = roots.SelectMany(node => Flatten(node, 0)).ToList();
        OnPropertyChanged(nameof(Rows));
        OnPropertyChanged(nameof(ReportRows));
        SendEmailCommand.NotifyCanExecuteChanged();
    }

    private static IEnumerable<WorkspaceNodeViewModel> Flatten(WorkspaceNodeViewModel node, int level)
    {
        node.SetTreeLevel(level);
        yield return node;
        if (!node.IsExpanded) yield break;
        foreach (var child in node.Children.OfType<WorkspaceNodeViewModel>().SelectMany(child => Flatten(child, level + 1)))
            yield return child;
    }
}

public partial class PointsViewModel : WorkspaceViewModel
{
    private readonly ISteampowerReportExportService excelExportService;
    private readonly IReportFileDialogService saveDialogService;
    private readonly ISteampowerReportPreviewService reportPreviewService;
    private DailyChartData? chartData;
    private bool chartDataIsCurrent;

    public PointsViewModel(SteampowerViewModel owner, ISteampowerReportExportService excelExportService, IReportFileDialogService saveDialogService, ISteampowerReportPreviewService reportPreviewService) : base(owner)
    {
        this.excelExportService = excelExportService;
        this.saveDialogService = saveDialogService;
        this.reportPreviewService = reportPreviewService;
    }

    public IReadOnlyList<string> SortOptions { get; } = ["По умолчанию", "ID", "CA", "Название", "Данные"];

    [ObservableProperty]
    private string searchText = string.Empty;

    [ObservableProperty]
    private string sortBy = "По умолчанию";

    [ObservableProperty]
    private bool sortDescending;

    public IReadOnlyList<WorkspaceNodeViewModel> Rows
    {
        get
        {
            var search = SearchText.Trim();
            IEnumerable<WorkspaceNodeViewModel> rows = Owner.PointNodes;
            if (search.Length > 0)
            {
                rows = rows.Where(point =>
                    point.Id.ToString().Contains(search, StringComparison.CurrentCultureIgnoreCase)
                    || point.Address.Contains(search, StringComparison.CurrentCultureIgnoreCase)
                    || point.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase)
                    || point.Caption.Contains(search, StringComparison.CurrentCultureIgnoreCase)
                    || point.ComPort.Contains(search, StringComparison.CurrentCultureIgnoreCase));
            }

            var orderedRows = SortBy switch
            {
                "ID" => rows.OrderBy(point => point.Id),
                "CA" => rows.OrderBy(point => ParseAddress(point.Address)),
                "Название" => rows.OrderBy(point => point.Name, StringComparer.CurrentCultureIgnoreCase),
                "Данные" => rows.OrderBy(point => point.DataShort, StringComparer.CurrentCultureIgnoreCase),
                _ => rows.OrderBy(point => point.DevOrder).ThenBy(point => point.Id)
            };
            return (SortDescending ? orderedRows.Reverse() : orderedRows).ToList();
        }
    }

    public IReadOnlyList<DailyMeasurementViewModel> DailyRows => Owner.DailyMeasurements;
    public IReadOnlyList<DailyMeasurementViewModel> SelectedDailyRows => Owner.SelectedDailyMeasurements;
    public DailyChartData? ChartData
    {
        get
        {
            if (chartDataIsCurrent) return chartData;
            chartDataIsCurrent = true;
            if (SelectedNode is not WorkspaceNodeViewModel point || point.Data is not (DataType.Power or DataType.Energy)
                || Owner.SelectedPeriod is not { } period) return chartData = null;

            var start = period.Choice switch
            {
                ArchivePeriod.FirstDecade => new DateTime(period.Date.Year, period.Date.Month, 1),
                ArchivePeriod.SecondDecade => new DateTime(period.Date.Year, period.Date.Month, 11),
                _ => new DateTime(period.Date.Year, period.Date.Month, 1)
            };
            var values = SelectedDailyRows
                .Where(row => row.Date >= start && row.Date <= period.Date)
                .OrderBy(row => row.Date)
                .Select(row => new DailyChartPoint(row.Date, row.ArchiveProfile, row.MeterConsumption, row.CalculatedConsumption))
                .ToArray();
            if (values.Length == 0 || values.All(item => !item.ArchiveProfile.HasValue && !item.MeterConsumption.HasValue && !item.CalculatedConsumption.HasValue)) return chartData = null;

            return chartData = new DailyChartData(point.Name, values);
        }
    }

    public bool HasChartData => chartData is not null;

    [RelayCommand]
    private async Task ExportExcelAsync()
    {
        var path = saveDialogService.SelectFile("Точки учета");
        if (path is not null)
            await Task.Run(() => excelExportService.ExportPoints(path, Rows, SelectedDailyRows));
    }

    private IReadOnlyList<(string Header, double Width)> PrintColumns { get; } =
    [
        ("ID", 30), ("CA", 30), ("Точка учета", 170), ("Начало", 58), ("Конец", 58),
        ("Счётчик", 50), ("КП", 35), ("КП×сч.", 52), ("Архив", 48), ("+/−", 42),
        ("кВт/ч*24*дн.", 55), ("кВт/ч", 40), ("К-т", 34), ("Расчёт", 48), ("Данные", 40), ("Порт", 40)
    ];

    private IEnumerable<IReadOnlyList<string>> PrintRows => Rows.Select(point => (IReadOnlyList<string>)
    [
        point.Id.ToString(System.Globalization.CultureInfo.CurrentCulture),
        point.Address,
        point.Name,
        SteampowerNumberFormat.Format(point.StartReading, 1),
        SteampowerNumberFormat.Format(point.EndReading, 1),
        SteampowerNumberFormat.Format(point.MeterConsumption, 0),
        SteampowerNumberFormat.Format(point.Klf, 1),
        SteampowerNumberFormat.Format(point.KlfConsumption, 0),
        SteampowerNumberFormat.Format(point.ArchiveProfile, 0),
        SteampowerNumberFormat.Format(point.Difference, 0),
        SteampowerNumberFormat.Format(point.ApC, 0),
        SteampowerNumberFormat.Format(point.Cnst, 2),
        SteampowerNumberFormat.Format(point.Coefficient, 2),
        SteampowerNumberFormat.Format(point.CalculatedConsumption, 0),
        point.DataShort,
        point.ComPort
    ]);

    [RelayCommand]
    private void PreviewPoints()
    {
        reportPreviewService.ShowPreview("Точки учета электроэнергии", PrintColumns, PrintRows);
    }

    internal void RefreshChartData()
    {
        chartDataIsCurrent = false;
        _ = ChartData;
        OnPropertyChanged(nameof(ChartData));
        OnPropertyChanged(nameof(HasChartData));
    }

    public string PeriodSummaryText
    {
        get
        {
            var period = Owner.SelectedPeriod;
            if (period is null || SelectedNode is not WorkspaceNodeViewModel point) return string.Empty;
            var periodStart = period.Choice switch
            {
                ArchivePeriod.FirstDecade => new DateTime(period.Date.Year, period.Date.Month, 1),
                ArchivePeriod.SecondDecade => new DateTime(period.Date.Year, period.Date.Month, 11),
                _ => new DateTime(period.Date.Year, period.Date.Month, 1)
            };
            var rows = SelectedDailyRows.Where(row => row.Date >= periodStart && row.Date <= period.Date).OrderBy(row => row.Date).ToList();
            var total = rows.FirstOrDefault()?.PeriodTotal;
            return total.HasValue
                ? $"{(point.Data == DataType.Power ? "Σ" : "Δ")} {SteampowerNumberFormat.Format(total.Value, 0)}"
                : string.Empty;
        }
    }

    partial void OnSearchTextChanged(string value) => OnPropertyChanged(nameof(Rows));
    partial void OnSortByChanged(string value) => OnPropertyChanged(nameof(Rows));
    partial void OnSortDescendingChanged(bool value) => OnPropertyChanged(nameof(Rows));

    private static int ParseAddress(string address) => int.TryParse(address, out var value) ? value : int.MaxValue;
}

public record DailyChartPoint(DateTime Date, double? ArchiveProfile, double? MeterConsumption, double? CalculatedConsumption);
public record DailyChartData(string Title, IReadOnlyList<DailyChartPoint> Points);

internal static class SteampowerNumberFormat
{
    public static string Format(double? value, int decimals)
    {
        if (!value.HasValue) return string.Empty;
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        var numberFormat = (System.Globalization.NumberFormatInfo)culture.NumberFormat.Clone();
        numberFormat.NumberGroupSeparator = " ";
        return value.Value.ToString($"N{decimals}", numberFormat);
    }
}

public partial class TemplatesViewModel : WorkspaceViewModel
{
    private readonly ISteampowerReportExportService excelExportService;
    private readonly IReportFileDialogService saveDialogService;
    private readonly ITemplateNodeEditorService templateNodeEditorDialogService;
    private readonly ISteampowerReportPreviewService reportPreviewService;

    public TemplatesViewModel(SteampowerViewModel owner, ISteampowerReportExportService excelExportService, IReportFileDialogService saveDialogService, ITemplateNodeEditorService templateNodeEditorDialogService, ISteampowerReportPreviewService reportPreviewService) : base(owner)
    {
        this.excelExportService = excelExportService;
        this.saveDialogService = saveDialogService;
        this.templateNodeEditorDialogService = templateNodeEditorDialogService;
        this.reportPreviewService = reportPreviewService;
    }

    [ObservableProperty] private IReadOnlyList<TemplateNodeViewModel> templateRoots = [];
    [ObservableProperty] private int selectedPointId;
    public IReadOnlyList<WorkspaceNodeViewModel> PointOptions => Owner.PointOptions;
    public bool IsSppSelected => Owner.SelectedNode is { DocId: DocumentType.SppTemplate };
    public string ExportName => IsSppSelected ? "Шаблон СПП" : "Шаблон баланса";
    public IEnumerable<NodeViewModel> SelectedTemplateNodes => GetDocumentRoot(Owner.SelectedNode?.DocId ?? DocumentType.None)?.Children ?? [];
    public IReadOnlyList<(string Header, double Width)> ReportColumns { get; } =
    [
        ("ID", 55), ("Родитель", 70), ("Содержание", 300), ("Тип", 80), ("Знак", 55),
        ("ID/CA", 80), ("type_id_t", 80), ("Код 1С", 80), ("Коэффициент", 85)
    ];
    public IReadOnlyList<IReadOnlyList<string>> ReportRows => SelectedTemplateNodes
        .SelectMany(node => FlattenTemplateReport(node, 0))
        .Select(item => (IReadOnlyList<string>)[
            item.Node.Id.ToString(System.Globalization.CultureInfo.CurrentCulture),
            item.Node.ParentId.ToString(System.Globalization.CultureInfo.CurrentCulture),
            $"{new string(' ', item.Level * 3)}{item.Node.Name}{(item.Node is TemplateNodeViewModel template && !string.IsNullOrEmpty(template.PointInfo) ? $" {template.PointInfo}" : string.Empty)}{(item.Node is TemplateNodeViewModel templateNode ? templateNode.SppTemplateSuffix : string.Empty)}",
            item.Node.TypeLabel,
            item.Node.CalculationIconSign switch { "+" => "+", "-" => "−", "__" => "!", _ => string.Empty },
            item.Node.TypeId.ToString(System.Globalization.CultureInfo.CurrentCulture),
            item.Node.TypeIdT.ToString(System.Globalization.CultureInfo.CurrentCulture),
            item.Node.Code1C,
            SteampowerNumberFormat.Format(item.Node.Koe, 2)
        ])
        .ToList();

    internal void ToggleTreeExpansion()
    {
        var nodes = TemplateRoots.SelectMany(FlattenTemplateNodes).ToList();
        SetTreeExpansion(nodes.Any(node => node.HasChildren && !node.IsExpanded));
    }

    private void SetTreeExpansion(bool expanded)
    {
        foreach (var node in TemplateRoots.SelectMany(FlattenTemplateNodes))
            node.IsExpanded = expanded;
        foreach (var root in TemplateRoots)
            root.IsExpanded = expanded;
    }

    [RelayCommand(CanExecute = nameof(CanExport))]
    private async Task ExportSelectedTemplateAsync()
    {
        try
        {
            var filePath = saveDialogService.SelectFile(ExportName);
            if (filePath is null) return;
            var name = ExportName;
            var nodes = SelectedTemplateNodes.ToList();
            await Task.Run(() => excelExportService.ExportTemplate(filePath, name, nodes));
            Owner.Status = $"Шаблон экспортирован: {filePath}";
        }
        catch (Exception exception)
        {
            Owner.Message = $"Ошибка экспорта шаблона: {exception.Message}";
        }
    }

    [RelayCommand(CanExecute = nameof(CanExport))]
    private void PreviewSelectedTemplate()
    {
        try
        {
            reportPreviewService.ShowPreviewWithIcons(ExportName, CompletePrintColumns, CompletePrintRows);
        }
        catch (Exception exception)
        {
            Owner.Message = $"Ошибка предпросмотра/печати шаблона: {exception.Message}";
        }
    }

    private static readonly IReadOnlyList<(string Header, double Width)> CompletePrintColumns =
    [
        ("Id", 42), ("ParentId", 52), ("DocId", 68), ("Level", 38), ("Name", 190),
        ("Caption", 105), ("Address", 55), ("ObjectType", 70), ("Sign", 42),
        ("TypeId", 52), ("TypeIdT", 58), ("DevOrder", 58), ("Code1C", 88), ("Tag", 70), ("Koe", 55)
    ];

    private IEnumerable<ReportPreviewRow> CompletePrintRows => SelectedTemplateNodes
        .SelectMany(node => FlattenTemplateReport(node, 0))
        .Select(item => new ReportPreviewRow([
            item.Node.Id.ToString(System.Globalization.CultureInfo.CurrentCulture),
            item.Node.ParentId.ToString(System.Globalization.CultureInfo.CurrentCulture),
            item.Node.DocId.ToString(),
            item.Level.ToString(System.Globalization.CultureInfo.CurrentCulture),
            item.Node.Name,
            item.Node.Model.Caption,
            item.Node.Model.Address,
            item.Node.Type.ToString(),
            item.Node.Sign,
            item.Node.TypeId.ToString(System.Globalization.CultureInfo.CurrentCulture),
            item.Node.TypeIdT.ToString(System.Globalization.CultureInfo.CurrentCulture),
            item.Node.DevOrder.ToString(System.Globalization.CultureInfo.CurrentCulture),
            item.Node.Code1C,
            item.Node.Model.Tag,
            SteampowerNumberFormat.Format(item.Node.Koe, 2)
        ], item.Node.Sign, item.Node.HasChildren, item.Level, 4));

    private bool CanExport() => !Owner.IsBusy && GetDocumentRoot(Owner.SelectedNode?.DocId ?? DocumentType.None) is not null;

    [RelayCommand(CanExecute = nameof(CanMoveNode))]
    private async Task MoveNodeAsync(NodeMoveRequest? request)
    {
        if (request is null) return;

        await MoveNodeAsync(request.Node, request.NewParent);
    }

    internal async Task MoveNodeAsync(NodeViewModel node, NodeViewModel newParent)
    {
        if (node is not TemplateNodeViewModel || newParent is not TemplateNodeViewModel
            || node.Id == newParent.Id || IsDescendant(newParent, node)) return;

        var treeNodes = TemplateRoots.SelectMany(FlattenNodes).ToList();
        var oldParent = treeNodes.FirstOrDefault(candidate => candidate.Children.Contains(node));
        if (oldParent is null) return;

        Owner.IsBusy = true;
        try
        {
            await Owner.SendRequestAsync(new SteampowerMoveTemplateNodeRequest(node.Id, newParent.Id));
            oldParent.RemoveChild(node);
            node.ParentId = newParent.Id;
            newParent.AddChild(node);
            Owner.SelectedNode = node;
            Owner.Status = $"Перемещено: {node.Name}";
        }
        catch (Exception exception)
        {
            Owner.Message = exception.Message;
        }
        finally
        {
            Owner.IsBusy = false;
        }
    }

    private bool CanMoveNode(NodeMoveRequest? request) => !Owner.IsBusy
        && request is not null
        && !request.Node.IsDocumentRoot
        && request.Node.DocId == request.NewParent.DocId;

    private static IEnumerable<NodeViewModel> FlattenNodes(NodeViewModel node) =>
        new[] { node }.Concat(node.Children.SelectMany(FlattenNodes));

    private static bool IsDescendant(NodeViewModel candidate, NodeViewModel ancestor) =>
        ancestor.Children.Any(child => child.Id == candidate.Id || IsDescendant(candidate, child));

    public void Load(IEnumerable<TemplateNodeModel> models)
    {
        var balanceRoot = CreateDocumentRoot(DocumentType.BalanceTemplate, "Баланс, подстанции");
        var sppRoot = CreateDocumentRoot(DocumentType.SppTemplate, "СПП");
        var nodes = models.Select(model => new TemplateNodeViewModel(model)).ToList();
        var byId = nodes.ToDictionary(node => node.Id);
        var roots = nodes.Where(node => node.ParentId == 0).ToList();
        foreach (var node in nodes.Where(node => node.ParentId != 0))
            if (byId.TryGetValue(node.ParentId, out var parent)) parent.AddChild(node);
        foreach (var root in roots)
            (root.DocId == DocumentType.BalanceTemplate ? balanceRoot : sppRoot).AddChild(root);
        sppRoot.IsExpanded = true;
        TemplateRoots = [balanceRoot, sppRoot];
    }

    [RelayCommand(CanExecute = nameof(CanAddTemplateNode))]
    private Task AddTemplateNodeAsync() => Owner.SelectedNode is { DocId: DocumentType.BalanceTemplate or DocumentType.SppTemplate } selected
        ? AddSelectedTemplateNodeAsync(selected)
        : Task.CompletedTask;

    private bool CanAddTemplateNode() => !Owner.IsBusy
        && Owner.SelectedNode is { DocId: DocumentType.BalanceTemplate or DocumentType.SppTemplate };

    private async Task AddSelectedTemplateNodeAsync(NodeViewModel selected)
    {
        var documentRoot = GetDocumentRoot(selected.DocId);
        var parent = selected.IsDocumentRoot ? documentRoot : FindNode(selected.DocId, selected.ParentId);
        var newParent = selected.IsDocumentRoot || selected.Type == ObjectType.Group ? selected : parent ?? documentRoot;
        var source = selected.IsDocumentRoot ? null : (TemplateNodeModel)selected.Model;
        var draft = templateNodeEditorDialogService.Show(source, selected.DocId, PointOptions.Select(point => (WorkspaceNodeModel)point.Model).ToList(), clearName: true);
        if (draft is null) return;

        var documentType = selected.DocId;
        var parentId = newParent?.IsDocumentRoot == true ? 0 : newParent?.Id ?? 0;
        var nodeId = 0;
        await Owner.RunBusy(async () =>
        {
            var added = await Owner.SendRequestAsync(new SteampowerCreateTemplateNodeRequest(documentType, parentId,
                selected.IsDocumentRoot ? null : selected.Id, draft.Name, draft.Type, draft.Sign,
                draft.PointId, draft.PointIdT, draft.Koe, draft.Code1C));
            if (added is null) return;
            var node = new TemplateNodeViewModel(added);
            nodeId = node.Id;
            newParent?.AddChild(node);
            Owner.SelectedNode = node;
        }, "");
        if (nodeId != 0) Owner.Status = $"Добавлена строка: ID {nodeId}";
    }

    [RelayCommand(CanExecute = nameof(CanEditTemplateNode))]
    private async Task EditTemplateNodeAsync()
    {
        if (Owner.SelectedNode is not TemplateNodeViewModel selected) return;
        var template = (TemplateNodeModel)selected.Model;
        var edit = templateNodeEditorDialogService.Show(template, selected.DocId, PointOptions.Select(point => (WorkspaceNodeModel)point.Model).ToList());
        if (edit is null) return;
        await SaveTemplateEditAsync(selected, edit);
    }

    private bool CanEditTemplateNode() => !Owner.IsBusy
        && Owner.SelectedNode is TemplateNodeViewModel { IsDocumentRoot: false };

    private static void ApplyEdit(TemplateNodeViewModel node, TemplateNodeEdit edit)
    {
        node.Name = edit.PointName ?? edit.Name;
        node.Type = edit.Type;
        node.Sign = edit.Sign;
        node.Koe = edit.Koe;
        node.Code1C = edit.Code1C;
        if (node.Type == ObjectType.Point)
        {
            node.TypeId = edit.PointId ?? 0;
            node.TypeIdT = edit.PointIdT ?? 0;
            if (edit.PointAddress is not null) node.Address = edit.PointAddress;
            else if (node.TypeId == 0 && node.TypeIdT == 0) node.Address = string.Empty;
            if (edit.PointCaption is not null) node.Caption = edit.PointCaption;
            else if (node.TypeId == 0 && node.TypeIdT == 0) node.Caption = string.Empty;
        }
        else
        {
            node.TypeId = 0;
            node.TypeIdT = 0;
            node.Address = string.Empty;
            node.Caption = string.Empty;
        }
    }

    private async Task SaveTemplateEditAsync(TemplateNodeViewModel node, TemplateNodeEdit edit)
    {
        var original = new TemplateNodeEdit(node.Name, node.Type, node.Sign, node.Koe, node.TypeId, node.TypeIdT,
            null, node.Address, node.Caption, node.Code1C);
        ApplyEdit(node, edit);
        try
        {
            await Owner.RunBusy(() => Owner.SendRequestAsync(new SteampowerUpdateTemplateNodeRequest((TemplateNodeModel)node.Model)), $"Сохранено: {node.Name}");
        }
        catch (Exception exception)
        {
            ApplyEdit(node, original);
            Owner.Message = exception.Message;
        }
    }

    [RelayCommand(CanExecute = nameof(CanSign))]
    private async Task SignAsync()
    {
        if (Owner.SelectedNode is not TemplateNodeViewModel selected) return;
        var edit = templateNodeEditorDialogService.Show((TemplateNodeModel)selected.Model, selected.DocId,
            PointOptions.Select(point => (WorkspaceNodeModel)point.Model).ToList());
        if (edit is null) return;
        await SaveTemplateEditAsync(selected, edit);
    }

    private bool CanSign() => !Owner.IsBusy
        && Owner.SelectedNode is { IsDocumentRoot: false, DocId: DocumentType.BalanceTemplate or DocumentType.SppTemplate };

    [RelayCommand(CanExecute = nameof(CanSetPoint))]
    private async Task SetPointAsync()
    {
        if (Owner.SelectedNode is not NodeViewModel node || SelectedPointId == 0) return;
        var point = PointOptions.FirstOrDefault(item => item.Id == SelectedPointId);
        if (point is null) return;
        var template = (TemplateNodeModel)node.Model;
        var edit = templateNodeEditorDialogService.Show(template, node.DocId,
            PointOptions.Select(item => (WorkspaceNodeModel)item.Model).ToList());
        if (edit is null) return;
        if (node is not TemplateNodeViewModel templateNode) return;
        await SaveTemplateEditAsync(templateNode, edit);
    }

    private bool CanSetPoint() => !Owner.IsBusy
        && IsSppSelected
        && Owner.SelectedNode is { IsDocumentRoot: false, DocId: DocumentType.SppTemplate }
        && SelectedPointId != 0;

    [RelayCommand(CanExecute = nameof(CanDeleteTemplateNode))]
    private async Task DeleteTemplateNodeAsync()
    {
        if (Owner.SelectedNode is not TemplateNodeViewModel selected) return;
        IReadOnlyList<TemplateNodeModel> children;
        try
        {
            children = await Owner.SendRequestAsync(new SteampowerGetTemplateNodeChildrenRequest(selected.DocId, selected.Id));
        }
        catch (Exception exception)
        {
            Owner.Message = exception.Message;
            return;
        }

        if (children.Count > 0)
        {
            var references = string.Join(Environment.NewLine, children.Select(child => $"ID {child.Id}: {child.Name}"));
            Owner.CalculationWorkflowDialogService.ShowWarning(
                "Удаление шаблона",
                $"Строка ID {selected.Id} не удалена. На неё ссылаются записи через Parent:{Environment.NewLine}{references}");
            return;
        }

        if (!Owner.CalculationWorkflowDialogService.Confirm(
            "Подтверждение удаления",
            $"Строка ID {selected.Id} ({selected.Name}) не имеет дочерних записей и будет удалена. Продолжить?")) return;

        var parent = FindNode(selected.DocId, selected.ParentId) ?? GetDocumentRoot(selected.DocId);
        try
        {
            await Owner.RunBusy(async () =>
            {
                if (!await Owner.SendRequestAsync(new SteampowerDeleteTemplateNodeRequest(selected.DocId, selected.Id))) return;
                parent?.RemoveChild(selected);
                Owner.SelectedNode = parent;
            }, $"Строка удалена: {selected.Name}");
        }
        catch (Exception exception)
        {
            Owner.Message = exception.Message;
            Owner.CalculationWorkflowDialogService.ShowWarning("Удаление шаблона", exception.Message);
        }
    }

    private bool CanDeleteTemplateNode() => !Owner.IsBusy
        && Owner.SelectedNode is TemplateNodeViewModel { IsDocumentRoot: false };

    internal void RefreshCommandStates()
    {
        AddTemplateNodeCommand.NotifyCanExecuteChanged();
        EditTemplateNodeCommand.NotifyCanExecuteChanged();
        DeleteTemplateNodeCommand.NotifyCanExecuteChanged();
        SignCommand.NotifyCanExecuteChanged();
        SetPointCommand.NotifyCanExecuteChanged();
        MoveNodeCommand.NotifyCanExecuteChanged();
        ExportSelectedTemplateCommand.NotifyCanExecuteChanged();
        PreviewSelectedTemplateCommand.NotifyCanExecuteChanged();
    }

    internal void OnSelectionChanged()
    {
        OnPropertyChanged(nameof(IsSppSelected));
        OnPropertyChanged(nameof(ExportName));
        OnPropertyChanged(nameof(SelectedTemplateNodes));
    }

    partial void OnTemplateRootsChanged(IReadOnlyList<TemplateNodeViewModel> value)
    {
        RefreshCommandStates();
    }

    private TemplateNodeViewModel? GetDocumentRoot(DocumentType documentType) => TemplateRoots.FirstOrDefault(root => root.DocId == documentType);

    private TemplateNodeViewModel? FindNode(DocumentType documentType, int id) =>
        GetDocumentRoot(documentType)?.Children.SelectMany(FlattenTemplateNodes).OfType<TemplateNodeViewModel>().FirstOrDefault(node => node.Id == id);

    private static IEnumerable<NodeViewModel> FlattenTemplateNodes(NodeViewModel node) => new[] { node }.Concat(node.Children.SelectMany(FlattenTemplateNodes));

    private static IEnumerable<(NodeViewModel Node, int Level)> FlattenTemplateReport(NodeViewModel node, int level)
    {
        yield return (node, level);
        foreach (var child in node.Children)
            foreach (var item in FlattenTemplateReport(child, level + 1))
                yield return item;
    }

    private static TemplateNodeViewModel CreateDocumentRoot(DocumentType documentType, string name) => new(new TemplateNodeModel
    {
        DocId = documentType,
        Type = ObjectType.Group,
        Name = name
    });

}
public partial class SummaryViewModel : WorkspaceViewModel
{
    private readonly HashSet<NodeViewModel> observedTotalNodes = [];
    private bool updatingTotalExpansion;
    private IReadOnlyList<WorkspaceNodeViewModel> totalRows = [];
    private readonly ISteampowerReportExportService excelExportService;
    private readonly IReportFileDialogService saveDialogService;
    private readonly ISteampowerReportPreviewService reportPreviewService;

    public SummaryViewModel(
        SteampowerViewModel owner,
        ISteampowerReportExportService excelExportService,
        IReportFileDialogService saveDialogService,
        ISteampowerReportPreviewService reportPreviewService) : base(owner)
    {
        this.excelExportService = excelExportService;
        this.saveDialogService = saveDialogService;
        this.reportPreviewService = reportPreviewService;
    }

    public IReadOnlyList<WorkspaceNodeViewModel> TotalNodes => totalRows;
    public IReadOnlyList<WorkspaceNodeViewModel> InputNodes => Owner.InputNodes;
    public ICommand SaveInputCommand => Owner.SaveInputCommand;

    internal void ToggleTreeExpansion()
    {
        var nodes = Owner.TotalNodes.ToList();
        SetTotalTreeExpansion(nodes.Any(node => node.HasChildren && !node.IsExpanded));
    }

    private void SetTotalTreeExpansion(bool expanded)
    {
        var nodes = Owner.TotalNodes.ToList();
        updatingTotalExpansion = true;
        foreach (var node in nodes) node.IsExpanded = expanded;
        updatingTotalExpansion = false;
        RebuildTotalRows(nodes);
    }

    internal void RefreshTotalRows()
    {
        foreach (var node in observedTotalNodes) node.PropertyChanged -= TotalNodeChanged;
        observedTotalNodes.Clear();

        var nodes = Owner.TotalNodes.ToList();
        var ids = nodes.Select(node => node.Id).ToHashSet();
        var roots = nodes.Where(node => !ids.Contains(node.ParentId)).ToList();
        foreach (var node in nodes)
        {
            node.IsExpanded = true;
            node.PropertyChanged += TotalNodeChanged;
            observedTotalNodes.Add(node);
        }

        RebuildTotalRows(roots);
    }

    private void TotalNodeChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (updatingTotalExpansion || e.PropertyName != nameof(NodeViewModel.IsExpanded)) return;
        RebuildTotalRows(Owner.TotalNodes);
    }

    private void RebuildTotalRows(IEnumerable<WorkspaceNodeViewModel> roots)
    {
        var nodes = Owner.TotalNodes.ToList();
        var ids = nodes.Select(node => node.Id).ToHashSet();
        var actualRoots = roots.Where(node => !ids.Contains(node.ParentId));
        totalRows = actualRoots.SelectMany(node => FlattenTotals(node, 0)).ToList();
        OnPropertyChanged(nameof(TotalNodes));
        OnPropertyChanged(nameof(TotalRows));
    }

    private static IEnumerable<WorkspaceNodeViewModel> FlattenTotals(WorkspaceNodeViewModel node, int level)
    {
        node.SetTreeLevel(level);
        yield return node;
        if (!node.IsExpanded) yield break;
        foreach (var child in node.Children.OfType<WorkspaceNodeViewModel>()
                     .Where(child => child.DocId == DocumentType.BalanceTotal)
                     .SelectMany(child => FlattenTotals(child, level + 1)))
            yield return child;
    }

    private static readonly IReadOnlyList<(string Header, double Width)> TotalColumns =
    [
        ("Содержание", 500), ("кВт", 100)
    ];

    private static readonly IReadOnlyList<(string Header, double Width)> InputColumns =
    [
        ("ID", 40), ("CA", 50), ("Точка учета", 240), ("Начало", 80), ("Конец", 80),
        ("Показание", 80), ("КП", 55), ("КП × показание", 95), ("Данные", 60)
    ];

    private IReadOnlyList<IReadOnlyList<string>> TotalRows => TotalNodes
        .Select(node => (IReadOnlyList<string>)[
            $"{new string(' ', node.TreeLevel * 3)}{node.Name}",
            SteampowerNumberFormat.Format(node.TotalValue, 0)
        ])
        .ToList();

    private IEnumerable<ReportPreviewRow> TotalPrintRows => TotalNodes
        .Select(node => new ReportPreviewRow(
            [node.Name, SteampowerNumberFormat.Format(node.TotalValue, 0)],
            node.Sign,
            node.IsExpanded,
            node.TreeLevel));

    private IReadOnlyList<IReadOnlyList<string>> InputRows => InputNodes
        .Select(node => (IReadOnlyList<string>)[
            node.Id.ToString(System.Globalization.CultureInfo.CurrentCulture),
            node.Address,
            node.Name,
            SteampowerNumberFormat.Format(node.StartReading, 1),
            SteampowerNumberFormat.Format(node.EndReading, 1),
            SteampowerNumberFormat.Format(node.Accounting, 1),
            SteampowerNumberFormat.Format(node.Klf, 1),
            SteampowerNumberFormat.Format(node.KlfConsumption, 0),
            node.DataShort
        ])
        .ToList();

    [RelayCommand]
    private void PreviewTotals() => reportPreviewService.ShowPreviewWithIcons("Итоги баланса", TotalColumns, TotalPrintRows);

    [RelayCommand]
    private async Task ExportTotalsAsync()
    {
        var filePath = saveDialogService.SelectFile("Итоги баланса");
        if (filePath is not null)
            await Task.Run(() => excelExportService.ExportReport(filePath, "Итоги баланса", TotalColumns.Select(column => column.Header).ToArray(), TotalRows));
    }

    [RelayCommand]
    private void PreviewInput() => reportPreviewService.ShowPreview("Ввод данных", InputColumns, InputRows);

    [RelayCommand]
    private async Task ExportInputAsync()
    {
        var filePath = saveDialogService.SelectFile("Ввод данных");
        if (filePath is not null)
            await Task.Run(() => excelExportService.ExportReport(filePath, "Ввод данных", InputColumns.Select(column => column.Header).ToArray(), InputRows));
    }
}
