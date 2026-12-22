using CommunityToolkit.Mvvm.ComponentModel;
using EnergyGate.Clients.Common.Models.Steampower;
using EnergyGate.Clients.Common.Services.Steampower;
using EnergyGate.Core.BusinessLogic.Steampower;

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

    private void LoadUnifiedTree(IReadOnlyList<WorkspaceNodeModel> workspace,
        IReadOnlyList<WorkspaceNodeViewModel> points, EnergyGate.Core.BusinessLogic.Contracts.CalculationAuditReport? audit, bool saved)
    {
        var inputs = workspace.Where(n => n.DocId is EnergyGate.Common.Enums.DocumentType.Points or EnergyGate.Common.Enums.DocumentType.None);
        var rows = UnifiedCalculationEngine.Calculate(inputs.Select(ClientMapper.ToDto));
        var models = rows.Select(ClientMapper.ToWorkspaceModel).ToList();
        var missing = models.Count(n => n.Type == EnergyGate.Common.Enums.ObjectType.Point && n.Ap == null);
        UnifiedStatus = missing == 0 ? "Проект единого баланса • без записи в архив"
            : $"Предварительный расчёт • строк точек без данных: {missing}. Итоги могут быть неполными.";
        OnlyUnifiedAuditChanges = false;
        unifiedNodes = WorkspaceTreeBuilder.Build(models).AllNodes;
        var auditNodes = unifiedWorkspace ? unifiedNodes : unifiedNodes.Concat(AllNodes.Except(points)).ToList();
        Points.ApplyAudit(points, audit, saved, auditNodes);
        foreach (var node in unifiedNodes.Where(n => n.HasChildren))
        {
            node.IsExpanded = node.TreeLevel == 0 || (node.TreeLevel == 1 && node.Sign != "");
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
