using System.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnergyGate.Common.Enums;
using EnergyGate.Clients.Common.Messages.Steampower;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Clients.Common.Models.Steampower;
using EnergyGate.Clients.Common.Formatting.Steampower;
using EnergyGate.Core.BusinessLogic.Steampower;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Abstractions.Interfaces.Steampower;

namespace EnergyGate.Clients.Common.ViewModels.Steampower;

/// <summary>Формирует и отображает расчет баланса подстанции.</summary>
public partial class CalculationViewModel : WorkspaceViewModel
{
    private bool CanExportUnified() => !Owner.IsBusy && Owner.UnifiedNodes.Count > 0;

    [RelayCommand(CanExecute = nameof(CanExportUnified))]
    private async Task ExportUnifiedAsync()
    {
        var rows = Owner.UnifiedNodes.Select(node => (IReadOnlyList<object?>)new object?[]
        {
            node.ArchivedPointDisplayName, node.TypeIdDisplay, node.Code1C, node.UnifiedValue,
            node.UnifiedFactor, node.ApPPlus, node.ApPMinus, node.BalP
        }).ToArray();
        var preview = Owner.UnifiedNodes.Select(node => new ReportPreviewRow(
            [node.ArchivedPointDisplayName, node.TypeIdDisplay, node.Code1C,
             NumberFormat.Format(node.UnifiedValue, 1), NumberFormat.Format(node.UnifiedFactor, 4),
             NumberFormat.Format(node.ApPPlus, 0), NumberFormat.Format(node.ApPMinus, 0), NumberFormat.Format(node.BalP, 0)],
            node.Sign, node.HasChildren, node.TreeLevel, IsPoint: node.IsPoint, IsEmphasized: node.IsReportRowEmphasized)).ToArray();
        await SaveAndPreviewAsync(new ReportDocument("unified-calculation", [new ReportSheetData(rows, preview)]));
    }
    private readonly HashSet<NodeViewModel> observedNodes = [];
    private bool updatingExpansion;
    private readonly IReportExportService excelExportService;
    private readonly IReportFileDialogService saveDialogService;
    private IReadOnlyList<WorkspaceNodeViewModel> gridRows = [];

    public CalculationViewModel(MainViewModel owner, IReportExportService excelExportService, IReportFileDialogService saveDialogService) : base(owner)
    {
        this.excelExportService = excelExportService;
        this.saveDialogService = saveDialogService;
    }

    protected override void OnOwnerPropertyChanged(string? propertyName)
    {
        if (propertyName == nameof(MainViewModel.AllNodes))
            RefreshGridRows();
    }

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
                    item.Node.TypeIdDisplay, item.Node.Code1C, NumberFormat.Format(item.Node.Ap, 0), NumberFormat.Format(item.Node.CalculationCoefficient, 2),
                    NumberFormat.Format(item.Node.ApPPlus, 0), NumberFormat.Format(item.Node.ApPMinus, 0), NumberFormat.Format(item.Node.BalP, 0)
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
                    item.Node.TypeIdDisplay, item.Node.Code1C, NumberFormat.Format(item.Node.Ap, 0), NumberFormat.Format(item.Node.CalculationCoefficient, 2),
                    NumberFormat.Format(item.Node.ApPPlus, 0), NumberFormat.Format(item.Node.ApPMinus, 0), NumberFormat.Format(item.Node.BalP, 0)
                ], item.Node.CalculationIconSign, item.Node.HasChildren, item.Level,
                    IsPoint: item.Node.IsPoint, IsEmphasized: item.Node.IsReportRowEmphasized));
        }
    }

    [RelayCommand]
    private async Task ExportExcelAsync()
    {
        if (await SaveAndPreviewAsync(new ReportDocument("balance-calculation", [CreateReportSheet(ReportRows, PrintRows)]))) return;
        var path = await saveDialogService.SelectFileAsync("Расчёт баланса подстанции");
        if (path is not null)
            await Task.Run(() => excelExportService.ExportReport(path, "Расчёт подстанции", ReportColumns.Select(column => column.Header).ToArray(), ReportRows, PrintRows));
    }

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

