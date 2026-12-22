using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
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

    public SummaryViewModel(
        MainViewModel owner,
        IReportExportService excelExportService,
        IReportFileDialogService saveDialogService) : base(owner)
    {
        this.excelExportService = excelExportService;
        this.saveDialogService = saveDialogService;
    }

    protected override void OnOwnerPropertyChanged(string? propertyName)
    {
        if (propertyName == nameof(MainViewModel.TotalNodes))
        {
            RefreshTotalRows();
            OnPropertyChanged(nameof(TotalNodes));
        }

        if (propertyName == nameof(MainViewModel.InputNodes))
        {
            OnlyInputAuditChanges = false;
            OnPropertyChanged(nameof(InputNodes));
            OnPropertyChanged(nameof(InputAuditNodes));
            OnPropertyChanged(nameof(HasInputAuditChanges));
        }
        if (propertyName == nameof(MainViewModel.SelectedPeriod))
        {
            OnPropertyChanged(nameof(InputStartHeader));
            OnPropertyChanged(nameof(InputEndHeader));
        }
    }

    public IReadOnlyList<WorkspaceNodeViewModel> TotalNodes => totalRows;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(InputAuditNodes))]
    private bool onlyInputAuditChanges;

    public IReadOnlyList<WorkspaceNodeViewModel> InputNodes => Owner.InputNodes;
    public bool HasInputAuditChanges => InputNodes.Any(row => row.HasAuditChanges);
    public IReadOnlyList<WorkspaceNodeViewModel> InputAuditNodes => OnlyInputAuditChanges
        ? InputNodes.Where(row => row.HasAuditChanges).ToList() : InputNodes;
    internal void RefreshInputAudit()
    {
        if (OnlyInputAuditChanges) OnPropertyChanged(nameof(InputAuditNodes));
        OnPropertyChanged(nameof(HasInputAuditChanges));
    }

    public string InputStartHeader => Owner.SelectedPeriod is { } period
        ? $"Начало {period.GetInputDates().Start:dd.MM.yyyy HH:mm:ss}" : "Начало";
    public string InputEndHeader => Owner.SelectedPeriod is { } period
        ? $"Конец {period.GetInputDates().End:dd.MM.yyyy HH:mm:ss}" : "Конец";

    public async Task CommitReadingAsync(WorkspaceNodeViewModel row, string column, string? text)
    {
        if (Owner.SelectedPeriod is not { } period || !InputNodes.Contains(row) || Owner.Period() != period)
        {
            Owner.Status = "Показание не сохранено. Сначала загрузите выбранный период.";
            return;
        }
        try
        {
            if (await row.SaveReadingAsync(period, column, text, Owner.SaveInputAsync))
            {
                var label = column switch
                {
                    nameof(row.StartReading) => InputStartHeader,
                    nameof(row.EndReading) => InputEndHeader,
                    _ => "Показание"
                };
                Owner.Status = $"Сохранено в БД: ID {row.Id}, {row.Name}, {label} — {text}";
                try
                {
                    await Owner.RefreshInputWorkspaceAsync(period);
                }
                catch (Exception exception)
                {
                    Owner.Status += $". Обновить сверку не удалось: {exception.Message}";
                }
            }
        }
        catch (Exception exception)
        {
            Owner.Status = $"Запись не подтверждена: {row.Name}. {exception.Message}";
        }
    }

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

    private IReadOnlyList<(string Header, double Width)> InputColumns =>
    [
        ("ID/CA", 120), ("Точка учета", 180), (InputStartHeader, 230), (InputEndHeader, 230),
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
    private async Task ExportTotalsAsync()
    {
        if (await SaveAndPreviewAsync(new ReportDocument("balance-totals", [CreateReportSheet(TotalRows, TotalPrintRows)]))) return;
        var filePath = await saveDialogService.SelectFileAsync("Итоги баланса");
        if (filePath is not null)
            await Task.Run(() => excelExportService.ExportReport(filePath, "Итоги баланса", TotalColumns.Select(column => column.Header).ToArray(), TotalRows, TotalPrintRows));
    }

    [RelayCommand]
    private async Task ExportInputAsync()
    {
        if (await SaveAndPreviewAsync(new ReportDocument("input-data", [CreateReportSheet(InputRows)]))) return;
        var filePath = await saveDialogService.SelectFileAsync("Ввод данных");
        if (filePath is not null)
            await Task.Run(() => excelExportService.ExportReport(filePath, "Ввод данных", InputColumns.Select(column => column.Header).ToArray(), InputRows));
    }
}
