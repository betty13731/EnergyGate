using System.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnergyGate.Common.Enums;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Clients.Common.Models.Steampower;
using EnergyGate.Clients.Common.Formatting.Steampower;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Abstractions.Interfaces.Steampower;

namespace EnergyGate.Clients.Common.ViewModels.Steampower;

/// <summary>Формирует отчет СПП по иерархии шаблона и расчетным данным.</summary>
public partial class SppReportViewModel : WorkspaceViewModel
{
    private readonly HashSet<NodeViewModel> observedNodes = [];
    private bool updatingExpansion;
    private readonly IReportExportService excelExportService;
    private readonly IReportFileDialogService saveDialogService;
    private readonly IReportPreviewService reportPreviewService;
    private IReadOnlyList<WorkspaceNodeViewModel> rows = [];

    public SppReportViewModel(MainViewModel owner, IReportExportService excelExportService, IReportFileDialogService saveDialogService, IReportPreviewService reportPreviewService) : base(owner)
    {
        this.excelExportService = excelExportService;
        this.saveDialogService = saveDialogService;
        this.reportPreviewService = reportPreviewService;
    }

    protected override void OnOwnerPropertyChanged(string? propertyName)
    {
        if (propertyName == nameof(MainViewModel.ReportNodes))
            RefreshRows();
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
                    IsPoint: item.Node.IsPoint, IsEmphasized: item.Node.IsReportRowEmphasized));
        }
    }

    [RelayCommand]
    private async Task ExportExcelAsync()
    {
        if (await SaveAndPreviewAsync(new ReportDocument("spp-report", [CreateReportSheet(ReportRows, PrintRows)]))) return;
        var path = await saveDialogService.SelectFileAsync("Отчёт СПП");
        if (path is not null)
            await Task.Run(() => excelExportService.ExportReport(path, "Отчёт СПП", ReportColumns.Select(column => column.Header).ToArray(), ReportRows, PrintRows));
    }

    private static string Format(double? value) =>
        NumberFormat.Format(value, 0);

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

