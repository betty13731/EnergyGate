using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;

namespace EnergyGate.Core.BusinessLogic.Steampower;

/// <summary>Единое поддерево расчёта и отдельные записи входных показаний.</summary>
public record UnifiedCalculationWorkspace(
    IReadOnlyList<MeasurementNodeDto> TreeNodes,
    IReadOnlyDictionary<int, MeasurementNodeDto> Points)
{
    /// <summary>Выбирает готовое поддерево от корня «Дебаланс» из загруженной структуры.</summary>
    public static UnifiedCalculationWorkspace FromUnifiedTree(IEnumerable<MeasurementNodeDto> workspace)
    {
        var nodes = workspace.ToList();
        var root = nodes.SingleOrDefault(IsUnifiedRoot);
        var treeIds = new HashSet<int>();
        if (root is not null)
        {
            var children = nodes.ToLookup(node => node.ParentId);
            var pending = new Stack<int>();
            pending.Push(root.Id);
            while (pending.TryPop(out var id))
            {
                if (!treeIds.Add(id)) continue;
                foreach (var child in children[id]) pending.Push(child.Id);
            }
        }

        var treeNodes = nodes.Where(node => treeIds.Contains(node.Id)).ToList();
        var pointIds = treeNodes.Where(node => node.Type == ObjectType.Point)
            .Select(node => node.TypeId != 0 ? node.TypeId : node.TypeIdT)
            .Where(id => id != 0)
            .ToHashSet();
        var points = nodes.Where(node => !treeIds.Contains(node.Id)
                && node.Type == ObjectType.Point
                && pointIds.Contains(node.Id))
            .ToDictionary(node => node.Id);

        return new UnifiedCalculationWorkspace(treeNodes, points);
    }

    private static bool IsUnifiedRoot(MeasurementNodeDto node) =>
        node.ParentId == 0
        && node.Type == ObjectType.Object
        && node.Name.Contains("Дебаланс", StringComparison.OrdinalIgnoreCase);
}
