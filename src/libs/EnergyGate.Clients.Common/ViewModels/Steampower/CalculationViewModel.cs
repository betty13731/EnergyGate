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
    private readonly HashSet<NodeViewModel> observedNodes = [];
    private bool updatingExpansion;
    private readonly IReportExportService excelExportService;
    private readonly IReportFileDialogService saveDialogService;
    private readonly ICalculationWorkflowDialogService calculationWorkflowDialogService;
    private readonly IReportPreviewService reportPreviewService;
    private IReadOnlyList<WorkspaceNodeViewModel> gridRows = [];

    public CalculationViewModel(MainViewModel owner, IReportExportService excelExportService, IReportFileDialogService saveDialogService, ICalculationWorkflowDialogService calculationWorkflowDialogService, IReportPreviewService reportPreviewService) : base(owner)
    {
        this.excelExportService = excelExportService;
        this.saveDialogService = saveDialogService;
        this.calculationWorkflowDialogService = calculationWorkflowDialogService;
        this.reportPreviewService = reportPreviewService;
    }

    protected override void OnOwnerPropertyChanged(string? propertyName)
    {
        if (propertyName == nameof(MainViewModel.AllNodes))
            RefreshGridRows();

        if (propertyName is nameof(MainViewModel.AllNodes)
            or nameof(MainViewModel.IsBusy)
            or nameof(MainViewModel.SelectedDate)
            or nameof(MainViewModel.SelectedChoice)
            or nameof(MainViewModel.SelectedPeriod))
            RefreshArchiveCommandStates();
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
        NumberFormat.Format(value, ParseDecimals(format));

    private static int ParseDecimals(string format) =>
        format.Length > 1 && int.TryParse(format.AsSpan(1), out var decimals) ? decimals : 0;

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

