using CommunityToolkit.Mvvm.ComponentModel;
using EnergyGate.Clients.Common.Models.Steampower;
using EnergyGate.Clients.Common.Services.Steampower;

namespace EnergyGate.Clients.Common.ViewModels.Steampower;

public partial class MainViewModel
{
    private IReadOnlyList<WorkspaceNodeViewModel> unifiedNodes = [];
    internal IReadOnlyList<WorkspaceNodeViewModel> UnifiedNodes => unifiedNodes;
    private bool changingExpansion;

    [ObservableProperty] private IReadOnlyList<WorkspaceNodeViewModel> unifiedRows = [];
    [ObservableProperty] private string unifiedStatus = string.Empty;

    [ObservableProperty] private bool onlyUnifiedAuditChanges;
    private readonly HashSet<int> auditPath = [];
    private readonly HashSet<int> expandedBeforeFilter = [];

    partial void OnOnlyUnifiedAuditChangesChanged(bool value)
    {
        changingExpansion = true;
        if (value)
        {
            expandedBeforeFilter.UnionWith(unifiedNodes.Where(row => row.IsExpanded).Select(row => row.Id));
            foreach (var row in unifiedNodes.Reverse())
            {
                if (auditPath.Contains(row.Id)) row.IsExpanded = true;
                if (row.HasAuditChanges || auditPath.Contains(row.Id))
                {
                    auditPath.Add(row.Id);
                    auditPath.Add(row.ParentId);
                }
            }
        }
        else
        {
            foreach (var row in unifiedNodes.Where(row => row.HasChildren))
                row.IsExpanded = expandedBeforeFilter.Contains(row.Id);
            expandedBeforeFilter.Clear();
            auditPath.Clear();
        }
        changingExpansion = false;
        RefreshUnifiedRows();
    }

    private void LoadUnifiedTree(IReadOnlyList<WorkspaceNodeModel> calculatedWorkspace,
        IReadOnlyList<WorkspaceNodeViewModel> points,
        EnergyGate.Core.BusinessLogic.Contracts.CalculationAuditReport? audit,
        bool hasArchive,
        bool publish,
        bool saved)
    {
        if (calculatedWorkspace.Count == 0)
        {
            OnlyUnifiedAuditChanges = false;
            unifiedNodes = [];
            UnifiedRows = [];
            UnifiedStatus = hasArchive
                ? "Архив не содержит единого расчётного дерева."
                : "Архива нет. Выполните расчёт, чтобы создать его.";
            Points.ApplyAudit(points, audit, saved, unifiedWorkspace ? [] : AllNodes.Except(points).ToList());
            return;
        }

        var models = calculatedWorkspace;
        var missing = models.Count(n => n.Type == EnergyGate.Common.Enums.ObjectType.Point && n.Ap == null);
        UnifiedStatus = saved
            ? "Расчёт сохранён в архив."
            : publish
                ? "Расчёт выполнен, архив не изменён."
                : hasArchive
                    ? "Расчёт загружен из архива."
                    : "Расчёт ещё не сохранён.";
        if (missing > 0)
            UnifiedStatus += $" Строк точек без данных: {missing}. Итоги могут быть неполными.";
        OnlyUnifiedAuditChanges = false;
        unifiedNodes = WorkspaceTreeBuilder.Build(models).AllNodes;
        var auditNodes = unifiedWorkspace ? unifiedNodes : unifiedNodes.Concat(AllNodes.Except(points)).ToList();
        Points.ApplyAudit(points, audit, saved, auditNodes);
        foreach (var node in unifiedNodes.Where(n => n.HasChildren))
        {
            node.IsExpanded = true;
            node.PropertyChanged += (_, args) =>
            {
                if (!changingExpansion && args.PropertyName == nameof(NodeViewModel.IsExpanded))
                    RefreshUnifiedRows();
            };
        }
        RefreshUnifiedRows();
    }

    private void ToggleUnifiedTree()
    {
        var branches = unifiedNodes.Where(n => n.HasChildren && (!OnlyUnifiedAuditChanges || auditPath.Contains(n.Id)));
        var expand = branches.Any(n => !n.IsExpanded);
        changingExpansion = true;
        foreach (var node in branches) node.IsExpanded = expand;
        changingExpansion = false;
        RefreshUnifiedRows();
    }

    private void RefreshUnifiedRows()
    {
        var visible = new List<WorkspaceNodeViewModel>();
        var hiddenBelow = int.MaxValue;
        foreach (var node in unifiedNodes)
        {
            if (OnlyUnifiedAuditChanges && !auditPath.Contains(node.Id)) continue;
            if (node.TreeLevel > hiddenBelow) continue;
            visible.Add(node);
            hiddenBelow = node.IsExpanded ? int.MaxValue : node.TreeLevel;
        }
        UnifiedRows = visible;
    }
}
