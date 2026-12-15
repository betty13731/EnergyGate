using System.ComponentModel;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Clients.Common.Abstractions.Interfaces;

namespace EnergyGate.Clients.Common.ViewModels.Steampower;

/// <summary>Общая логика представлений вкладок, связанных с деревом рабочего пространства.</summary>
public abstract class WorkspaceViewModel : ViewModelBase
{
    protected WorkspaceViewModel(MainViewModel owner) { Owner = owner; owner.PropertyChanged += OwnerChanged; }
    public MainViewModel Owner { get; }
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

    protected virtual void OnOwnerPropertyChanged(string? propertyName) { }

    private void OwnerChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.SelectedNode))
            OnPropertyChanged(nameof(SelectedNode));

        OnOwnerPropertyChanged(e.PropertyName);
    }
}
