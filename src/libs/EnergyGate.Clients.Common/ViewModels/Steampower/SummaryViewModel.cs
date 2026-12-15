using System.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnergyGate.Common.Enums;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Clients.Common.Models.Steampower;
using EnergyGate.Clients.Common.Formatting.Steampower;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Abstractions.Interfaces.Steampower;

namespace EnergyGate.Clients.Common.ViewModels.Steampower;

/// <summary>Предоставляет итоговые значения баланса и команды ввода показаний.</summary>
public partial class SummaryViewModel : WorkspaceViewModel
{
    private readonly HashSet<NodeViewModel> observedTotalNodes = [];
    private bool updatingTotalExpansion;
    private IReadOnlyList<WorkspaceNodeViewModel> totalRows = [];
    private readonly IReportExportService excelExportService;
    private readonly IReportFileDialogService saveDialogService;
    private readonly IReportPreviewService reportPreviewService;

    public SummaryViewModel(
        MainViewModel owner,
        IReportExportService excelExportService,
        IReportFileDialogService saveDialogService,
        IReportPreviewService reportPreviewService) : base(owner)
    {
        this.excelExportService = excelExportService;
        this.saveDialogService = saveDialogService;
        this.reportPreviewService = reportPreviewService;
    }

    protected override void OnOwnerPropertyChanged(string? propertyName)
    {
        if (propertyName == nameof(MainViewModel.TotalNodes))
        {
            RefreshTotalRows();
            OnPropertyChanged(nameof(TotalNodes));
        }

        if (propertyName == nameof(MainViewModel.InputNodes))
            OnPropertyChanged(nameof(InputNodes));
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
                    NumberFormat.Format(item.Node.TotalValue, 0)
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
                    [item.Node.Name, NumberFormat.Format(item.Node.TotalValue, 0)],
                    item.Node.Sign,
                    item.Node.HasChildren,
                    item.Level));
        }
    }

    private IReadOnlyList<IReadOnlyList<string>> InputRows => InputNodes
        .Select(node => (IReadOnlyList<string>)[
            node.IdAddressDisplay,
            node.Name,
            NumberFormat.Format(node.StartReading, 1),
            NumberFormat.Format(node.EndReading, 1),
            NumberFormat.Format(node.Accounting, 1),
            NumberFormat.Format(node.Klf, 1),
            NumberFormat.Format(node.KlfConsumption, 0),
            node.DataShort
        ])
        .ToList();

    [RelayCommand]
    private Task PreviewTotalsAsync() => reportPreviewService.ShowPreviewWithIconsAsync("Итоги баланса", TotalColumns, TotalPrintRows);

    [RelayCommand]
    private async Task ExportTotalsAsync()
    {
        if (await SaveAndPreviewAsync(new ReportDocument("balance-totals", [CreateReportSheet(TotalRows, TotalPrintRows)]))) return;
        var filePath = await saveDialogService.SelectFileAsync("Итоги баланса");
        if (filePath is not null)
            await Task.Run(() => excelExportService.ExportReport(filePath, "Итоги баланса", TotalColumns.Select(column => column.Header).ToArray(), TotalRows, TotalPrintRows));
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
