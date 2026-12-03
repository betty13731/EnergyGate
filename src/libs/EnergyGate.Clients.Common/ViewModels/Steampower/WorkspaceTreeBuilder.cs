using EnergyGate.Clients.Common.Models;
using EnergyGate.Clients.Common.Models.Steampower;
using EnergyGate.Common.Enums;

namespace EnergyGate.Clients.Common.ViewModels.Steampower;

/// <summary>Строит связанные узлы представления из плоского списка рабочего пространства.</summary>
internal class WorkspaceTreeBuilder
{
    /// <summary>Создает дерево и отдельные коллекции узлов для вкладок Steampower.</summary>
    public static WorkspaceTreeBuildResult Build(IReadOnlyList<WorkspaceNodeModel> workspace)
    {
        var allNodes = workspace.Select(model => new WorkspaceNodeViewModel(model)).ToList();
        var byId = allNodes.ToDictionary(node => node.Id);
        var pointNodes = new List<WorkspaceNodeViewModel>();
        var reportNodes = new List<WorkspaceNodeViewModel>();
        var totalNodes = new List<WorkspaceNodeViewModel>();
        var inputNodes = new List<WorkspaceNodeViewModel>();
        var pointOptions = new List<WorkspaceNodeViewModel>();

        foreach (var node in allNodes)
        {
            if (node.ParentId != 0 && byId.TryGetValue(node.ParentId, out var parent))
                parent.AddChild(node);

            if (node.Type == ObjectType.Point && (node.DocId == DocumentType.Points || node.DocId == DocumentType.None))
                pointNodes.Add(node);
            if (node.DocId == DocumentType.SppTemplate)
                reportNodes.Add(node);
            if (node.DocId == DocumentType.BalanceTotal)
                totalNodes.Add(node);
            if (node.Type == ObjectType.Point
                && node.DocId is DocumentType.Points or DocumentType.None
                && node.Auto == "w"
                && node.Data is DataType.Power or DataType.Energy)
                inputNodes.Add(node);
            if (node.DocId == DocumentType.Points && node.Type == ObjectType.Point)
                pointOptions.Add(node);
        }

        var totalNodeIds = totalNodes.Select(node => node.Id).ToHashSet();
        totalNodes = totalNodes
            .Where(node => !totalNodeIds.Contains(node.ParentId))
            .SelectMany(node => FlattenTotals(node, 0))
            .ToList();

        return new WorkspaceTreeBuildResult(allNodes, pointNodes, reportNodes, totalNodes, inputNodes, pointOptions);
    }

    private static IEnumerable<WorkspaceNodeViewModel> FlattenTotals(WorkspaceNodeViewModel node, int level)
    {
        node.SetTreeLevel(level);
        yield return node;
        foreach (var child in node.Children.OfType<WorkspaceNodeViewModel>().Where(item => item.DocId == DocumentType.BalanceTotal))
            foreach (var descendant in FlattenTotals(child, level + 1))
                yield return descendant;
    }
}

/// <summary>Содержит дерево и подготовленные для вкладок выборки узлов.</summary>
internal record WorkspaceTreeBuildResult(
    IReadOnlyList<WorkspaceNodeViewModel> AllNodes,
    IReadOnlyList<WorkspaceNodeViewModel> PointNodes,
    IReadOnlyList<WorkspaceNodeViewModel> ReportNodes,
    IReadOnlyList<WorkspaceNodeViewModel> TotalNodes,
    IReadOnlyList<WorkspaceNodeViewModel> InputNodes,
    IReadOnlyList<WorkspaceNodeViewModel> PointOptions);
