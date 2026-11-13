using System.ComponentModel;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Clients.Common.Abstractions.Interfaces;

namespace EnergyGate.Clients.Common.ViewModels.Steampower;

/// <summary>Общая логика представлений вкладок, связанных с деревом рабочего пространства.</summary>
public abstract class WorkspaceViewModel : ViewModelBase
{
    protected WorkspaceViewModel(SteampowerViewModel owner) { Owner = owner; owner.PropertyChanged += OwnerChanged; }
    public SteampowerViewModel Owner { get; }
    public NodeViewModel? SelectedNode { get => Owner.SelectedNode; set { if (Owner.SelectedNode == value) return; Owner.SelectedNode = value; OnPropertyChanged(); } }

    /// <summary>Передает отчет в общий workflow сохранения и предпросмотра.</summary>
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
            if (this is PointsViewModel points) points.RefreshChartData();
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
