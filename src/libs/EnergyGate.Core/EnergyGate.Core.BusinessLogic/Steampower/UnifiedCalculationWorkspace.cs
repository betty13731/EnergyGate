using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;

namespace EnergyGate.Core.BusinessLogic.Steampower;

public record UnifiedCalculationWorkspace(
    IReadOnlyList<MeasurementNodeDto> TreeNodes,
    IReadOnlyDictionary<int, MeasurementNodeDto> Points)
{
    public static UnifiedCalculationWorkspace FromWorkspace(IEnumerable<MeasurementNodeDto> workspace)
    {
        var nodes = workspace.ToList();
        var treeNodes = nodes.Where(node => node.DocId is DocumentType.BalanceTemplate
                or DocumentType.SppTemplate or DocumentType.BalanceTotal)
            .ToList();
        var points = nodes.Where(node => node.Type == ObjectType.Point
                && node.DocId is DocumentType.Points or DocumentType.None)
            .ToDictionary(node => node.Id);

        return new UnifiedCalculationWorkspace(treeNodes, points);
    }
}
