using System.ComponentModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnergyGate.Common.Enums;
using EnergyGate.Clients.Common.Messages.Steampower;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Clients.Common.Formatting;
using EnergyGate.Clients.Common.ViewModels.Dialogs;
using EnergyGate.Core.BusinessLogic.Steampower;
using EnergyGate.Clients.Common.Abstractions.Interfaces;

namespace EnergyGate.Clients.Common.ViewModels.Steampower;

public record NodeMoveRequest(NodeViewModel Node, NodeViewModel NewParent);

public abstract class WorkspaceViewModel : ViewModelBase
{
    protected WorkspaceViewModel(SteampowerViewModel owner) { Owner = owner; owner.PropertyChanged += OwnerChanged; }
    public SteampowerViewModel Owner { get; }
    public NodeViewModel? SelectedNode { get => Owner.SelectedNode; set { if (Owner.SelectedNode == value) return; Owner.SelectedNode = value; OnPropertyChanged(); } }

    protected async Task<bool> SaveAndPreviewAsync(ReportDocument document)
    {
        if (Owner.ReportExportWorkflow is not { } workflow) return false;
        try
        {
            var path = await workflow.SaveAndPreviewAsync(document);
            if (path is not null) Owner.Status = $"Отчёт сохранён: {path}";
        }
        catch (Exception exception)
        {
            Owner.Message = $"Не удалось экспортировать отчёт: {exception.Message}";
        }
        return true;
    }

    protected static ReportSheetData CreateReportSheet(
        IEnumerable<IReadOnlyList<string>> rows,
        IEnumerable<ReportPreviewRow>? previewRows = null) =>
        new(rows.Select(row => (IReadOnlyList<object?>)row).ToArray(), previewRows?.ToArray());

    // Печатное и экспортируемое дерево обходится полностью; экранное IsExpanded влияет только на отображение.
    protected static IEnumerable<(WorkspaceNodeViewModel Node, int Level)> FlattenForPrint(
        IEnumerable<WorkspaceNodeViewModel> roots,
        Func<WorkspaceNodeViewModel, bool> includeNode)
    {
        foreach (var root in roots)
            foreach (var item in FlattenForPrint(root, 0, includeNode))
                yield return item;
    }

    private static IEnumerable<(WorkspaceNodeViewModel Node, int Level)> FlattenForPrint(
        WorkspaceNodeViewModel node,
        int level,
        Func<WorkspaceNodeViewModel, bool> includeNode)
    {
        if (!includeNode(node)) yield break;
        yield return (node, level);
        foreach (var child in node.Children.OfType<WorkspaceNodeViewModel>())
            foreach (var item in FlattenForPrint(child, level + 1, includeNode))
                yield return item;
    }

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
        if (e.PropertyName is nameof(SteampowerViewModel.PointOptions))
        {
            OnPropertyChanged(nameof(TemplatesViewModel.PointOptions));
            if (this is TemplatesViewModel templates) templates.RefreshPointNames();
        }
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
    private readonly IReportPdfExportService pdfExportService;
    private readonly ICalculationWorkflowDialogService calculationWorkflowDialogService;
    private readonly ISteampowerReportPreviewService reportPreviewService;
    private IReadOnlyList<WorkspaceNodeViewModel> gridRows = [];

    public CalculationViewModel(SteampowerViewModel owner, ISteampowerReportExportService excelExportService, IReportFileDialogService saveDialogService, IReportPdfExportService pdfExportService, ICalculationWorkflowDialogService calculationWorkflowDialogService, ISteampowerReportPreviewService reportPreviewService) : base(owner)
    {
        this.excelExportService = excelExportService;
        this.saveDialogService = saveDialogService;
        this.pdfExportService = pdfExportService;
        this.calculationWorkflowDialogService = calculationWorkflowDialogService;
        this.reportPreviewService = reportPreviewService;
    }

    [RelayCommand]
    private Task PreviewReportAsync() => reportPreviewService.ShowPreviewWithIconsAsync("Расчёт баланса подстанции", ReportColumns, PrintRows);

    public IReadOnlyList<WorkspaceNodeViewModel> GridRows => gridRows;
    public IReadOnlyList<(string Header, double Width)> ReportColumns { get; } =
    [
        ("Содержание", 300), ("ID/CA", 95), ("Код 1С", 85), ("Учёт, кВт", 95),
        ("К-т", 65), ("+Учёт×К-т, кВт", 125), ("−Учёт×К-т, кВт", 125), ("Баланс, кВт", 110)
    ];
    public IReadOnlyList<IReadOnlyList<string>> ReportRows
    {
        get
        {
            var nodes = Owner.AllNodes.Where(node => node.DocId == DocumentType.BalanceTemplate).ToList();
            var nodeIds = nodes.Select(node => node.Id).ToHashSet();
            return FlattenForPrint(nodes.Where(node => !nodeIds.Contains(node.ParentId)),
                    node => node.DocId == DocumentType.BalanceTemplate)
                .Select(item => (IReadOnlyList<string>)[
                    $"{new string(' ', item.Level * 3)}{(item.Node.CalculationIconSign switch { "+" => "+ ", "-" => "− ", "__" => "! ", _ => string.Empty })}{item.Node.ArchivedPointDisplayName}",
                    item.Node.TypeIdDisplay, item.Node.Code1C, Format(item.Node.Ap), Format(item.Node.CalculationCoefficient, "F2"),
                    Format(item.Node.ApPPlus), Format(item.Node.ApPMinus), Format(item.Node.BalP)
                ]).ToList();
        }
    }
    private IEnumerable<ReportPreviewRow> PrintRows
    {
        get
        {
            var nodes = Owner.AllNodes.Where(node => node.DocId == DocumentType.BalanceTemplate).ToList();
            var nodeIds = nodes.Select(node => node.Id).ToHashSet();
            return FlattenForPrint(nodes.Where(node => !nodeIds.Contains(node.ParentId)),
                node => node.DocId == DocumentType.BalanceTemplate)
                .Select(item => new ReportPreviewRow(
                [
                    item.Node.ArchivedPointDisplayName,
                    item.Node.TypeIdDisplay, item.Node.Code1C, Format(item.Node.Ap), Format(item.Node.CalculationCoefficient, "F2"),
                    Format(item.Node.ApPPlus), Format(item.Node.ApPMinus), Format(item.Node.BalP)
                ], item.Node.CalculationIconSign, item.Node.HasChildren, item.Level,
                    IsPoint: item.Node.IsPoint, IsEmphasized: item.Node.HasChildren || item.Node.IsPoint));
        }
    }

    [RelayCommand]
    private async Task ExportExcelAsync()
    {
        if (await SaveAndPreviewAsync(new ReportDocument("balance-calculation", [CreateReportSheet(ReportRows, PrintRows)]))) return;
        var path = await saveDialogService.SelectFileAsync("Расчёт баланса подстанции");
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
        if (!await calculationWorkflowDialogService.ConfirmAsync(
                "Сохранение расчёта в архив",
                $"Заменить строки arch_tree_schema за {period.Label} {period.Date:yyyy-MM-dd} текущим расчётом? Заголовок периода в archs останется без изменений.")) return;

        Owner.IsBusy = true;
        Owner.Message = "Сохранение строк расчёта в arch_tree_schema...";
        try
        {
            var nodes = Owner.AllNodes.Select(node => node.Model).OfType<WorkspaceNodeModel>().ToList();
            await Owner.SendRequestAsync<SteampowerSaveArchiveTreeRequest, bool>(new SteampowerSaveArchiveTreeRequest(nodes, period));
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
        if (!await calculationWorkflowDialogService.ConfirmAsync(
                "Удаление расчёта из архива",
                $"Удалить архив и запись периода за {period.Label} {period.Date:yyyy-MM-dd}? Будут удалены строки arch_tree_schema и запись периода из archs.")) return;

        Owner.IsBusy = true;
        Owner.Message = "Удаление архива и записи периода...";
        try
        {
            var deleted = await Owner.SendRequestAsync<SteampowerDeleteArchiveTreeRequest, int>(new SteampowerDeleteArchiveTreeRequest(period));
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

    /* Email sending is temporarily disabled.
    internal async Task SendEmailAsync(string recipientEmail)
    {
        var tempDirectory = Path.Combine(Path.GetTempPath(), $"steampower-balance-{Guid.NewGuid():N}");
        var path = Path.Combine(tempDirectory, "Расчёт баланса подстанции.pdf");
        string? errorMessage = null;
        try
        {
            Directory.CreateDirectory(tempDirectory);
            await Task.Run(() => pdfExportService.ExportReport(path, "Расчёт баланса подстанции", ReportColumns, PrintRows.Select(row => (IReadOnlyList<string>)row.ToPdfValues())));
            await emailReportService.SendAsync(recipientEmail, "Расчёт баланса подстанции", path);
            Owner.Status = "Отчёт расчёта подстанции отправлен по email.";
        }
        catch (Exception exception)
        {
            errorMessage = exception.Message;
        }
        finally
        {
            try
            {
                if (Directory.Exists(tempDirectory))
                {
                    File.Delete(path);
                    Directory.Delete(tempDirectory);
                }
            }
            catch (Exception exception)
            {
                errorMessage = errorMessage is null
                    ? $"Не удалось удалить временный файл отчёта: {exception.Message}"
                    : $"{errorMessage}{Environment.NewLine}Не удалось удалить временный файл отчёта: {exception.Message}";
            }
        }

        if (errorMessage is not null) Owner.Message = errorMessage;
    }
    */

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
    private readonly IReportPdfExportService pdfExportService;
    private readonly ISteampowerReportPreviewService reportPreviewService;
    private IReadOnlyList<WorkspaceNodeViewModel> rows = [];

    public SppReportViewModel(SteampowerViewModel owner, ISteampowerReportExportService excelExportService, IReportFileDialogService saveDialogService, IReportPdfExportService pdfExportService, ISteampowerReportPreviewService reportPreviewService) : base(owner)
    {
        this.excelExportService = excelExportService;
        this.saveDialogService = saveDialogService;
        this.pdfExportService = pdfExportService;
        this.reportPreviewService = reportPreviewService;
    }

    [RelayCommand]
    private Task PreviewReportAsync() => reportPreviewService.ShowPreviewWithIconsAsync("Отчёт СПП", ReportColumns, PrintRows);

    public IReadOnlyList<WorkspaceNodeViewModel> Rows => rows;
    public IReadOnlyList<(string Header, double Width)> ReportColumns { get; } =
    [
        ("Содержание", 400), ("ID/CA", 95), ("Код 1С", 85), ("кВт", 80), ("Итого, кВт", 90)
    ];
    public IReadOnlyList<IReadOnlyList<string>> ReportRows
    {
        get
        {
            var nodes = Owner.ReportNodes.ToList();
            var nodeIds = nodes.Select(node => node.Id).ToHashSet();
            return FlattenForPrint(nodes.Where(node => !nodeIds.Contains(node.ParentId)),
                    node => node.DocId == DocumentType.SppTemplate)
                .Select(item => (IReadOnlyList<string>)[
                    $"{new string(' ', item.Level * 3)}{(item.Node.Sign switch { "+" => "+ ", "-" => "− ", "__" => "! ", _ => string.Empty })}{item.Node.SppReportName}",
                    item.Node.TypeIdDisplay, item.Node.SppReportCode1C, Format(item.Node.SppDetailValue), Format(item.Node.SppTotalValue)
                ]).ToList();
        }
    }
    private IEnumerable<ReportPreviewRow> PrintRows
    {
        get
        {
            var nodes = Owner.ReportNodes.ToList();
            var nodeIds = nodes.Select(node => node.Id).ToHashSet();
            return FlattenForPrint(nodes.Where(node => !nodeIds.Contains(node.ParentId)),
                    node => node.DocId == DocumentType.SppTemplate)
                .Select(item => new ReportPreviewRow(
                [
                    item.Node.SppReportName,
                    item.Node.TypeIdDisplay, item.Node.SppReportCode1C, Format(item.Node.SppDetailValue), Format(item.Node.SppTotalValue)
                ], item.Node.Sign, item.Node.HasChildren, item.Level,
                    IsPoint: item.Node.IsPoint, IsEmphasized: item.Node.HasChildren || item.Node.IsPoint));
        }
    }

    [RelayCommand]
    private async Task ExportExcelAsync()
    {
        if (await SaveAndPreviewAsync(new ReportDocument("spp-report", [CreateReportSheet(ReportRows, PrintRows)]))) return;
        var path = await saveDialogService.SelectFileAsync("Отчёт СПП");
        if (path is not null)
            await Task.Run(() => excelExportService.ExportReport(path, "Отчёт СПП", ReportColumns.Select(column => column.Header).ToArray(), ReportRows));
    }

    private static string Format(double? value) =>
        SteampowerNumberFormat.Format(value, 0);

    /* Email sending is temporarily disabled.
    internal async Task SendEmailAsync(string recipientEmail)
    {
        var tempDirectory = Path.Combine(Path.GetTempPath(), $"steampower-spp-{Guid.NewGuid():N}");
        var path = Path.Combine(tempDirectory, "Отчёт СПП.pdf");
        string? errorMessage = null;
        try
        {
            Directory.CreateDirectory(tempDirectory);
            await Task.Run(() => pdfExportService.ExportReport(path, "Отчёт СПП", ReportColumns, PrintRows.Select(row => (IReadOnlyList<string>)row.ToPdfValues())));
            await emailReportService.SendAsync(recipientEmail, "Отчёт СПП", path);
            Owner.Status = "Отчёт СПП отправлен по email.";
        }
        catch (Exception exception)
        {
            errorMessage = exception.Message;
        }
        finally
        {
            try
            {
                if (Directory.Exists(tempDirectory))
                {
                    File.Delete(path);
                    Directory.Delete(tempDirectory);
                }
            }
            catch (Exception exception)
            {
                errorMessage = errorMessage is null
                    ? $"Не удалось удалить временный файл отчёта: {exception.Message}"
                    : $"{errorMessage}{Environment.NewLine}Не удалось удалить временный файл отчёта: {exception.Message}";
            }
        }

        if (errorMessage is not null) Owner.Message = errorMessage;
    }
    */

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

    public IReadOnlyList<DailyMeasurementViewModel> SelectedDailyRows => Owner.SelectedDailyMeasurements;
    public DailyChartData? ChartData
    {
        get
        {
            if (chartDataIsCurrent) return chartData;
            chartDataIsCurrent = true;
            if (SelectedNode is not WorkspaceNodeViewModel point || point.Data is not (DataType.Power or DataType.Energy)
                || Owner.SelectedPeriod is not { } period) return chartData = null;

            var start = GetPeriodStart(period);
            var rowsByDate = SelectedDailyRows
                .Where(row => row.Date >= start && row.Date <= period.Date)
                .ToDictionary(row => row.Date.Date);
            var values = Enumerable.Range(0, (period.Date.Date - start).Days + 1)
                .Select(offset =>
                {
                    var date = start.AddDays(offset);
                    rowsByDate.TryGetValue(date, out var row);
                    return new DailyChartPoint(date, row?.ArchiveProfile, row?.MeterConsumption, row?.CalculatedConsumption);
                })
                .ToArray();
            if (values.Length == 0 || values.All(item => !item.ArchiveProfile.HasValue && !item.MeterConsumption.HasValue && !item.CalculatedConsumption.HasValue)) return chartData = null;

            return chartData = new DailyChartData(point.Name, values);
        }
    }

    public bool HasChartData => chartData is not null;

    [RelayCommand]
    private async Task ExportExcelAsync()
    {
        if (await SaveAndPreviewAsync(CreateReportDocument())) return;
        var path = await saveDialogService.SelectFileAsync("Точки учета");
        if (path is not null)
            await Task.Run(() => excelExportService.ExportPoints(path, Rows, SelectedDailyRows));
    }

    private ReportDocument CreateReportDocument()
    {
        var pointRows = Rows.Select(point => (IReadOnlyList<object?>)[
            point.IdAddressDisplay, point.Name, point.StartReading, point.EndReading, point.MeterConsumption,
            point.Klf, point.KlfConsumption, point.ArchiveProfile, point.Difference, point.ApC, point.Cnst,
            point.Coefficient, point.CalculatedConsumption, point.DataShort, point.ComPort
        ]).ToArray();
        var dailyRows = SelectedDailyRows.Select(row => (IReadOnlyList<object?>)[
            row.Date, row.StartValue, row.EndValue, row.MeterConsumption, row.KlfConsumption, row.ArchiveProfile,
            row.Difference, row.ConstantValue, row.ConstantPerHour, row.CalculatedConsumption
        ]).ToArray();
        return new ReportDocument("points", [new ReportSheetData(pointRows), new ReportSheetData(dailyRows)]);
    }

    private IReadOnlyList<(string Header, double Width)> PrintColumns { get; } =
    [
        ("ID/CA", 90), ("Точка учета", 180), ("Начало", 100), ("Конец", 100),
        ("Счётчик", 66), ("КП", 42), ("КП×сч.", 70), ("Архив", 65), ("+/−", 52),
        ("кВт/ч*24*дн.", 78), ("кВт/ч", 52), ("К-т", 45), ("Расчёт", 70), ("Данные", 50), ("Порт", 60)
    ];

    private IEnumerable<IReadOnlyList<string>> PrintRows => Rows.Select(point => (IReadOnlyList<string>)
    [
        point.IdAddressDisplay,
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
    private Task PreviewPointsAsync()
    {
        return reportPreviewService.ShowPreviewAsync("Точки учета электроэнергии", PrintColumns, PrintRows);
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
            var periodStart = GetPeriodStart(period);
            var rows = SelectedDailyRows.Where(row => row.Date >= periodStart && row.Date <= period.Date).OrderBy(row => row.Date).ToList();
            var total = rows.FirstOrDefault()?.PeriodTotal;
            return total.HasValue
                ? $"{(point.Data == DataType.Power ? "Σ" : "Δ")} {SteampowerNumberFormat.Format(total.Value, 0)}"
                : string.Empty;
        }
    }

    private static DateTime GetPeriodStart(ReportPeriod period) => new(period.Date.Year, period.Date.Month, 1);

    partial void OnSearchTextChanged(string value) => OnPropertyChanged(nameof(Rows));
    partial void OnSortByChanged(string value) => OnPropertyChanged(nameof(Rows));
    partial void OnSortDescendingChanged(bool value) => OnPropertyChanged(nameof(Rows));

    private static int ParseAddress(string address) => int.TryParse(address, out var value) ? value : int.MaxValue;
}

public record DailyChartPoint(DateTime Date, double? ArchiveProfile, double? MeterConsumption, double? CalculatedConsumption);
public record DailyChartData(string Title, IReadOnlyList<DailyChartPoint> Points);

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
            var layoutId = IsSppSelected ? "spp-template" : "balance-template";
            if (await SaveAndPreviewAsync(new ReportDocument(layoutId, [CreateReportSheet(ReportRows)]))) return;
            var filePath = await saveDialogService.SelectFileAsync(ExportName);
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
    private async Task PreviewSelectedTemplateAsync()
    {
        try
        {
            await reportPreviewService.ShowPreviewWithIconsAsync(ExportName, CompletePrintColumns, CompletePrintRows);
        }
        catch (Exception exception)
        {
            Owner.Message = $"Ошибка предпросмотра/печати шаблона: {exception.Message}";
        }
    }

    private static readonly IReadOnlyList<(string Header, double Width)> CompletePrintColumns =
    [
        ("Содержание", 1000)
    ];

    // Печать включает все дочерние узлы независимо от экранного раскрытия и сохраняет уровень дерева для отступа.
    private IEnumerable<ReportPreviewRow> CompletePrintRows => SelectedTemplateNodes
        .SelectMany(node => FlattenTemplateReport(node, 0))
        .Select(item =>
        {
            var content = item.Node is TemplateNodeViewModel template ? template.TemplateViewText : item.Node.Name;
            return new ReportPreviewRow([content], item.Node.Sign, item.Node.HasChildren, item.Level);
        });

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
            await Owner.SendRequestAsync<SteampowerMoveTemplateNodeRequest, bool>(new SteampowerMoveTemplateNodeRequest(node.Id, newParent.Id));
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
        RefreshPointNames();
    }

    internal void RefreshPointNames()
    {
        var pointsById = PointOptions.ToDictionary(point => point.Id);
        foreach (var node in TemplateRoots.SelectMany(FlattenTemplateNodes).OfType<TemplateNodeViewModel>())
        {
            var pointId = node.TypeId != 0 ? node.TypeId : node.TypeIdT;
            if (pointsById.TryGetValue(pointId, out var point))
            {
                node.PointName = point.Name;
                node.PointAddress = point.Address;
            }
            else
            {
                node.PointName = string.Empty;
                node.PointAddress = node.Address;
            }
        }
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
        var draft = await templateNodeEditorDialogService.ShowAsync(source, selected.DocId, PointOptions.Select(point => (WorkspaceNodeModel)point.Model).ToList(), clearName: true);
        if (draft is null) return;

        var documentType = selected.DocId;
        var parentId = newParent?.IsDocumentRoot == true ? 0 : newParent?.Id ?? 0;
        var nodeId = 0;
        await Owner.RunBusy(async () =>
        {
            var added = await Owner.SendRequestAsync<SteampowerCreateTemplateNodeRequest, TemplateNodeModel?>(new SteampowerCreateTemplateNodeRequest(documentType, parentId,
                selected.IsDocumentRoot ? null : selected.Id, draft.Name, draft.Type, draft.Sign,
                draft.PointId, draft.PointIdT, draft.Koe, draft.Code1C));
            if (added is null) return;
            var node = new TemplateNodeViewModel(added);
            nodeId = node.Id;
            newParent?.AddChild(node);
            RefreshPointNames();
            Owner.SelectedNode = node;
        }, "");
        if (nodeId != 0) Owner.Status = $"Добавлена строка: ID {nodeId}";
    }

    [RelayCommand(CanExecute = nameof(CanEditTemplateNode))]
    private async Task EditTemplateNodeAsync()
    {
        if (Owner.SelectedNode is not TemplateNodeViewModel selected) return;
        var template = (TemplateNodeModel)selected.Model;
        var edit = await templateNodeEditorDialogService.ShowAsync(template, selected.DocId, PointOptions.Select(point => (WorkspaceNodeModel)point.Model).ToList());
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
        RefreshPointNames();
        try
        {
            await Owner.RunBusy(() => Owner.SendRequestAsync<SteampowerUpdateTemplateNodeRequest, bool>(new SteampowerUpdateTemplateNodeRequest((TemplateNodeModel)node.Model)), $"Сохранено: {node.Name}");
        }
        catch (Exception exception)
        {
            ApplyEdit(node, original);
            RefreshPointNames();
            Owner.Message = exception.Message;
        }
    }

    [RelayCommand(CanExecute = nameof(CanSign))]
    private async Task SignAsync()
    {
        if (Owner.SelectedNode is not TemplateNodeViewModel selected) return;
        var edit = await templateNodeEditorDialogService.ShowAsync((TemplateNodeModel)selected.Model, selected.DocId,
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
        var edit = await templateNodeEditorDialogService.ShowAsync(template, node.DocId,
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
            children = await Owner.SendRequestAsync<SteampowerGetTemplateNodeChildrenRequest, IReadOnlyList<TemplateNodeModel>>(new SteampowerGetTemplateNodeChildrenRequest(selected.DocId, selected.Id));
        }
        catch (Exception exception)
        {
            Owner.Message = exception.Message;
            return;
        }

        if (children.Count > 0)
        {
            var references = string.Join(Environment.NewLine, children.Select(child => $"ID {child.Id}: {child.Name}"));
            await Owner.CalculationWorkflowDialogService.ShowWarningAsync(
                "Удаление шаблона",
                $"Строка ID {selected.Id} не удалена. На неё ссылаются записи через Parent:{Environment.NewLine}{references}");
            return;
        }

        if (!await Owner.CalculationWorkflowDialogService.ConfirmAsync(
            "Подтверждение удаления",
            $"Строка ID {selected.Id} ({selected.Name}) не имеет дочерних записей и будет удалена. Продолжить?")) return;

        var parent = FindNode(selected.DocId, selected.ParentId) ?? GetDocumentRoot(selected.DocId);
        try
        {
            await Owner.RunBusy(async () =>
            {
                if (!await Owner.SendRequestAsync<SteampowerDeleteTemplateNodeRequest, bool>(new SteampowerDeleteTemplateNodeRequest(selected.DocId, selected.Id))) return;
                parent?.RemoveChild(selected);
                Owner.SelectedNode = parent;
            }, $"Строка удалена: {selected.Name}");
        }
        catch (Exception exception)
        {
            Owner.Message = exception.Message;
            await Owner.CalculationWorkflowDialogService.ShowWarningAsync("Удаление шаблона", exception.Message);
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
    public IRelayCommand SaveInputCommand => Owner.SaveInputCommand;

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
        ("Содержание", 400), ("кВт", 80)
    ];

    private static readonly IReadOnlyList<(string Header, double Width)> InputColumns =
    [
        ("ID/CA", 120), ("Точка учета", 180), ("Начало", 110), ("Конец", 110),
        ("Показание", 130), ("КП", 70), ("КП × показание", 140), ("Данные", 75)
    ];

    private IReadOnlyList<IReadOnlyList<string>> TotalRows
    {
        get
        {
            var nodes = Owner.TotalNodes.ToList();
            var nodeIds = nodes.Select(node => node.Id).ToHashSet();
            return FlattenForPrint(nodes.Where(node => !nodeIds.Contains(node.ParentId)),
                    node => node.DocId == DocumentType.BalanceTotal)
                .Select(item => (IReadOnlyList<string>)[
                    $"{new string(' ', item.Level * 3)}{item.Node.Name}",
                    SteampowerNumberFormat.Format(item.Node.TotalValue, 0)
                ]).ToList();
        }
    }

    private IEnumerable<ReportPreviewRow> TotalPrintRows
    {
        get
        {
            var nodes = Owner.TotalNodes.ToList();
            var nodeIds = nodes.Select(node => node.Id).ToHashSet();
            return FlattenForPrint(nodes.Where(node => !nodeIds.Contains(node.ParentId)),
                    node => node.DocId == DocumentType.BalanceTotal)
                .Select(item => new ReportPreviewRow(
                    [item.Node.Name, SteampowerNumberFormat.Format(item.Node.TotalValue, 0)],
                    item.Node.Sign,
                    item.Node.HasChildren,
                    item.Level));
        }
    }

    private IReadOnlyList<IReadOnlyList<string>> InputRows => InputNodes
        .Select(node => (IReadOnlyList<string>)[
            node.IdAddressDisplay,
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
    private Task PreviewTotalsAsync() => reportPreviewService.ShowPreviewWithIconsAsync("Итоги баланса", TotalColumns, TotalPrintRows);

    [RelayCommand]
    private async Task ExportTotalsAsync()
    {
        if (await SaveAndPreviewAsync(new ReportDocument("balance-totals", [CreateReportSheet(TotalRows)]))) return;
        var filePath = await saveDialogService.SelectFileAsync("Итоги баланса");
        if (filePath is not null)
            await Task.Run(() => excelExportService.ExportReport(filePath, "Итоги баланса", TotalColumns.Select(column => column.Header).ToArray(), TotalRows));
    }

    [RelayCommand]
    private Task PreviewInputAsync() => reportPreviewService.ShowPreviewAsync("Ввод данных", InputColumns, InputRows);

    [RelayCommand]
    private async Task ExportInputAsync()
    {
        if (await SaveAndPreviewAsync(new ReportDocument("input-data", [CreateReportSheet(InputRows)]))) return;
        var filePath = await saveDialogService.SelectFileAsync("Ввод данных");
        if (filePath is not null)
            await Task.Run(() => excelExportService.ExportReport(filePath, "Ввод данных", InputColumns.Select(column => column.Header).ToArray(), InputRows));
    }
}
