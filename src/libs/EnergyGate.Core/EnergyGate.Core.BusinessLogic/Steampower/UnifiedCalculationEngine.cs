using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Services;

namespace EnergyGate.Core.BusinessLogic.Steampower;

/// <summary>Вычисляет единый баланс по структуре выбранного расчётного workspace.</summary>
public static class UnifiedCalculationEngine
{
    public static IReadOnlyList<MeasurementNodeDto> Calculate(UnifiedCalculationWorkspace workspace)
    {
        var rows = workspace.TreeNodes.Select(SteampowerWorkspaceMapper.CloneNode).ToList();
        if (!rows.Any(IsUnifiedRoot)) return [];
        foreach (var node in rows) ResetCalculatedValues(node);

        var points = workspace.Points;
        var children = rows.ToLookup(node => node.ParentId);
        var result = new List<MeasurementNodeDto>();
        foreach (var root in children[0]) Visit(root, 0);
        return result;

        void Visit(MeasurementNodeDto node, int level)
        {
            node.Level = level;
            result.Add(node);
            if (node.Type == ObjectType.Point)
            {
                if (!points.TryGetValue(node.TypeId != 0 ? node.TypeId : node.TypeIdT, out var point)) return;
                node.Address = point.Address;
                node.Caption = point.Name;
                if (string.IsNullOrWhiteSpace(node.Name)) node.Name = point.Name;
                else node.ArchivePointName = point.Name;
                var coefficient = point.Coefficient.GetValueOrDefault() == 0 ? 1 : point.Coefficient.GetValueOrDefault();
                const int tsnHalf = 100622;
                var spp = node.DocId == DocumentType.SppTemplate || node.ParentId == tsnHalf;
                node.Coefficient = (spp ? 1 : coefficient) * (node.Koe ?? 1);
                if (point.Accounting is not double value) return;
                node.Ap = spp ? Round(value * coefficient) : value;
                var amount = Round(spp ? node.Ap.Value * (node.Koe ?? 1) : value * coefficient * (node.Koe ?? 1));
                if (node.Sign == "+") node.ApPPlus = amount;
                if (node.Sign == "-") node.ApPMinus = amount;
                return;
            }

            foreach (var child in children[node.Id].OrderBy(child => child.Type == ObjectType.Point))
            {
                Visit(child, level + 1);
                if (child.Sign == "__") continue;
                if (node.DocId == DocumentType.BalanceTemplate || child.Type == ObjectType.Point)
                {
                    if (child.ApPPlus is double plus) node.ApPPlus = (node.ApPPlus ?? 0) + plus;
                    if (child.ApPMinus is double minus) node.ApPMinus = (node.ApPMinus ?? 0) + minus;
                    continue;
                }

                if (child.TotalValue is not double amount) continue;
                var contribution = Round(amount * (child.Koe ?? 1));
                if (child.Sign == "+") node.ApPPlus = (node.ApPPlus ?? 0) + contribution;
                if (child.Sign == "-") node.ApPMinus = (node.ApPMinus ?? 0) + contribution;
            }
            if (node.ApPPlus.HasValue || node.ApPMinus.HasValue)
                node.BalP = (node.ApPPlus ?? 0) - (node.ApPMinus ?? 0);
            if (node.DocId == DocumentType.SppTemplate) node.BalP ??= 0;
            node.TotalValue = node.Tag switch
            {
                "ap+" => node.ApPPlus,
                "ap-" => node.ApPMinus,
                _ => node.BalP
            };
        }
    }

    private static bool IsUnifiedRoot(MeasurementNodeDto node) =>
        node.DocId == DocumentType.BalanceTotal
        && node.ParentId == 0
        && node.Type == ObjectType.Object
        && node.Name.Contains("Дебаланс", StringComparison.OrdinalIgnoreCase);

    private static void ResetCalculatedValues(MeasurementNodeDto node)
    {
        node.Ap = null;
        node.ApP = null;
        node.ApPPlus = null;
        node.ApPMinus = null;
        node.BalP = null;
        node.Calculated = null;
        node.ReportValue = null;
        node.SppDetailValue = null;
        node.SppTotalValue = null;
        node.TotalValue = null;
        node.Coefficient = null;
        node.Accounting = null;
    }

    private static double Round(double number) => Math.Round(number, MidpointRounding.AwayFromZero);
}
