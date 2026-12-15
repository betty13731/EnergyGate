namespace EnergyGate.Clients.Common.ViewModels.Steampower;

public static class TemplateTreeTraversal
{
    public static IEnumerable<(NodeViewModel Node, int Level)> Flatten(IEnumerable<NodeViewModel> roots)
    {
        foreach (var root in roots)
        {
            foreach (var item in Flatten(root, 0))
                yield return item;
        }
    }

    private static IEnumerable<(NodeViewModel Node, int Level)> Flatten(NodeViewModel node, int level)
    {
        yield return (node, level);
        foreach (var child in node.Children)
        {
            foreach (var item in Flatten(child, level + 1))
                yield return item;
        }
    }
}
