using EnergyGate.Clients.Common.Models.Steampower;
using EnergyGate.Common.Enums;

namespace EnergyGate.Clients.Common.ViewModels.Steampower;

internal static class TemplateTreeBuilder
{
    public static IReadOnlyList<TemplateNodeViewModel> Build(
        IEnumerable<TemplateNodeModel> models,
        IReadOnlyList<WorkspaceNodeViewModel> pointOptions, bool unified = false)
    {
        if (unified)
        {
            var allNodes = models.Select(model => new TemplateNodeViewModel(model)).ToList();
            var byId = allNodes.ToDictionary(node => node.Id);
            foreach (var node in allNodes)
            {
                if (node.ParentId != 0 && byId.TryGetValue(node.ParentId, out var parent))
                    parent.AddChild(node);
            }

            var unifiedRoots = allNodes.Where(node => node.ParentId == 0).ToArray();
            RefreshPointNames(unifiedRoots, pointOptions);
            return unifiedRoots;
        }

        var balanceRoot = CreateDocumentRoot(DocumentType.BalanceTemplate, "Баланс, подстанции");
        var sppRoot = CreateDocumentRoot(DocumentType.SppTemplate, "СПП");
        var nodes = models.Where(model => model.DocId is DocumentType.BalanceTemplate or DocumentType.SppTemplate)
            .Select(model => new TemplateNodeViewModel(model)).ToList();
        var nodesById = nodes.ToDictionary(node => node.Id);

        foreach (var node in nodes.Where(node => node.ParentId != 0))
        {
            if (nodesById.TryGetValue(node.ParentId, out var parent))
                parent.AddChild(node);
        }

        foreach (var root in nodes.Where(node => node.ParentId == 0))
            (root.DocId == DocumentType.BalanceTemplate ? balanceRoot : sppRoot).AddChild(root);

        sppRoot.IsExpanded = true;
        var roots = new[] { balanceRoot, sppRoot };
        RefreshPointNames(roots, pointOptions);
        return roots;
    }

    public static void RefreshPointNames(
        IReadOnlyList<TemplateNodeViewModel> roots,
        IReadOnlyList<WorkspaceNodeViewModel> pointOptions)
    {
        var pointsById = pointOptions.ToDictionary(point => point.Id);
        foreach (var node in TemplateTreeTraversal.Flatten(roots)
                     .Select(item => item.Node).OfType<TemplateNodeViewModel>())
        {
            var pointId = node.TypeId != 0 ? node.TypeId : node.TypeIdT;
            if (pointsById.TryGetValue(pointId, out var point))
            {
                node.PointName = point.Name;
                node.PointAddress = point.Address;
            }
            else
            {
                node.PointName = string.Empty;
                node.PointAddress = node.Address;
            }
        }
    }

    private static TemplateNodeViewModel CreateDocumentRoot(DocumentType documentType, string name) => new(new TemplateNodeModel
    {
        DocId = documentType,
        Type = ObjectType.Group,
        Name = name
    });
}
