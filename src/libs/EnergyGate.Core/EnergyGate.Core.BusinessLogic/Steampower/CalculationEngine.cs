namespace EnergyGate.Core.BusinessLogic.Steampower;

using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;

/// <summary>Рассчитывает производные значения узлов после загрузки показаний приборов.</summary>
public static class CalculationEngine
{
    public static void ApplyDerivedValues(IReadOnlyList<MeasurementNodeDto> nodes, bool recalculateSppValues = true)
    {
        var byId = nodes.ToDictionary(node => node.Id);
        // Consumers are allowed to pass a flat result from the data service.  Do
        // not rely on the WPF view model having populated Children in advance.
        var children = nodes.GroupBy(node => node.ParentId)
            .ToDictionary(group => group.Key, group => group.ToList());
        foreach (var node in nodes.Where(node => node.DocId == DocumentType.BalanceTemplate && node.Type == ObjectType.Point))
        {
            if (!byId.TryGetValue(GetPointId(node), out var source)) continue;
            node.Coefficient = source.Coefficient;
            var coefficient = source.Coefficient.GetValueOrDefault() == 0 ? 1 : source.Coefficient!.Value;
            node.Ap = source.Accounting ?? 0;
            var value = Math.Round(source.Accounting.GetValueOrDefault() * coefficient * node.Koe.GetValueOrDefault(1), 0, MidpointRounding.AwayFromZero);
            node.ApP ??= Math.Round(source.Accounting.GetValueOrDefault() * coefficient, 0, MidpointRounding.AwayFromZero);
            node.ApPPlus = node.Sign == "+" ? value : null;
            node.ApPMinus = node.Sign == "-" ? value : null;
            node.BalP = null;
            node.Accounting = source.Accounting;
        }

        foreach (var node in nodes.Where(node => node.DocId == DocumentType.BalanceTemplate)
                     .OrderByDescending(node => GetDepth(node, byId)))
        {
            if (node.Type == ObjectType.Point) continue;
            var descendants = children.GetValueOrDefault(node.Id, [])
                .Where(child => child.DocId == DocumentType.BalanceTemplate && child.Sign != "__")
                .ToList();
            node.ApP = null;
            node.ApPPlus = SumNullable(descendants.Select(child => child.ApPPlus));
            node.ApPMinus = SumNullable(descendants.Select(child => child.ApPMinus));
            node.BalP = node.ApPPlus.HasValue && node.ApPMinus.HasValue
                ? node.ApPPlus.Value - node.ApPMinus.Value
                : null;
            node.Accounting = null;
        }

        var sppNodes = nodes.Where(node => node.DocId == DocumentType.SppTemplate).ToList();
        foreach (var node in sppNodes)
        {
            node.ReportValue = null;
            if (node.Type == ObjectType.Point)
            {
                if (!byId.TryGetValue(GetPointId(node), out var source)) continue;
                var coefficient = source.Coefficient.GetValueOrDefault() == 0 ? 1 : source.Coefficient!.Value;
                node.Ap = Math.Round(source.Accounting.GetValueOrDefault() * coefficient, 0, MidpointRounding.AwayFromZero);
                node.ApP = node.Ap;
                node.ReportValue = node.Ap;
            }
            else
            {
                node.ApP = 0;
            }
        }

        foreach (var node in sppNodes.Where(item => item.Type == ObjectType.Point && !string.IsNullOrEmpty(item.Sign)))
        {
            var parentId = node.ParentId;
            var value = (node.Sign == "-" ? -1 : 1) * node.ApP.GetValueOrDefault();
            var coefficient = node.Koe.GetValueOrDefault(1);
            while (parentId != 0 && byId.TryGetValue(parentId, out var parent))
            {
                value = Math.Round(coefficient * value, 0, MidpointRounding.AwayFromZero);
                parent.ApP = parent.ApP.GetValueOrDefault() + value;
                parent.ReportValue = parent.ApP;
                if (string.IsNullOrEmpty(parent.Sign)) break;
                value = parent.Sign == "-" ? -value : value;
                coefficient = parent.Koe.GetValueOrDefault(1);
                parentId = parent.ParentId;
            }
        }

        foreach (var node in sppNodes.Where(item => item.Type != ObjectType.Point))
            node.ReportValue = node.ApP;

        // Keep compatibility with old templates where 200939 was a detached
        // total row. Once it has children, the regular tree calculation above
        // is authoritative.
        foreach (var source in sppNodes.Where(node => node.Id == 200939
                     && !sppNodes.Any(child => child.ParentId == node.Id)))
        {
            var total = sppNodes.Where(node => node.ParentId == 0 && node.Id != source.Id)
                .Sum(node => node.ApP.GetValueOrDefault());
            source.ApP = total;
            source.ReportValue = total;
        }

        // Replaced by the SPP tree: 200939 is now the parent of the included
        // top-level groups, whose signs control whether their totals reach it.
        // Previously this special case summed every root group directly:
        // foreach (var source in sppNodes.Where(node => node.Id == 200939))
        // {
        //     var total = sppNodes.Where(node => node.ParentId == 0 && node.Id != source.Id)
        //         .Sum(node => node.ApP.GetValueOrDefault());
        //     source.ApP = total;
        //     source.ReportValue = total;
        // }

        PopulateSppReportValues(nodes);

        var balanceTotals = nodes.Where(node => node.DocId == DocumentType.BalanceTotal).ToList();
        foreach (var node in balanceTotals)
        {
            node.TotalValue = byId.TryGetValue(GetPointId(node), out var source)
                ? GetBalanceTotalValue(source, node.Tag)
                : 0;
        }

        foreach (var node in balanceTotals.Where(item => item.TypeId != 0 && !string.IsNullOrEmpty(item.Sign)))
        {
            var parentId = node.ParentId;
            var value = (node.Sign == "-" ? -1 : 1) * node.TotalValue.GetValueOrDefault();
            var coefficient = node.Koe.GetValueOrDefault(1);
            while (parentId != 0 && byId.TryGetValue(parentId, out var parent))
            {
                value = Math.Round(coefficient * value, 0, MidpointRounding.AwayFromZero);
                parent.TotalValue = parent.TotalValue.GetValueOrDefault() + value;
                if (string.IsNullOrEmpty(parent.Sign)) break;
                value = parent.Sign == "-" ? -value : value;
                coefficient = parent.Koe.GetValueOrDefault(1);
                parentId = parent.ParentId;
            }
        }
    }

    private static double? GetBalanceTotalValue(MeasurementNodeDto source, string? tag) => tag switch
    {
        "ap+" or "ap_p+" => source.ApPPlus,
        "ap-" or "ap_p-" => source.ApPMinus,
        "bal" or "bal_p" => source.BalP,
        "ap_p" => source.ApP,
        "ap" => source.Ap,
        _ => source.Accounting
    };

    private static int GetDepth(MeasurementNodeDto node, IReadOnlyDictionary<int, MeasurementNodeDto> byId)
    {
        var depth = 0;
        var current = node;
        var visited = new HashSet<int>();
        while (current.ParentId != 0 && visited.Add(current.Id) && byId.TryGetValue(current.ParentId, out var parent))
        {
            depth++;
            current = parent;
        }
        return depth;
    }

    private static int GetPointId(MeasurementNodeDto node) => node.TypeId != 0 ? node.TypeId : node.TypeIdT;

    /// <summary>
    /// Rebuilds the report-only columns from the values persisted in an archive.
    /// The archive stores Ap/ApP, but not ReportValue or the two SPP display columns.
    /// </summary>
    public static void PopulateSppReportValuesFromStoredValues(IReadOnlyList<MeasurementNodeDto> nodes)
    {
        foreach (var node in nodes.Where(node => node.DocId == DocumentType.SppTemplate))
        {
            var value = node.Type == ObjectType.Point ? node.Ap ?? node.ApP : node.ApP;
            node.SppDetailValue = ((node.Level == 1 && node.Type != ObjectType.Point) || node.Level > 1)
                ? value
                : null;
            node.SppTotalValue = node.Level == 0 || node.Level == 1 && !string.IsNullOrEmpty(node.Sign)
                ? node.Type == ObjectType.Point ? value : value * node.Koe.GetValueOrDefault(1)
                : null;
        }
    }

    private static void PopulateSppReportValues(IReadOnlyList<MeasurementNodeDto> nodes)
    {
        foreach (var node in nodes.Where(node => node.DocId == DocumentType.SppTemplate))
        {
            var value = node.ReportValue;
            node.SppDetailValue = ((node.Level == 1 && node.Type != ObjectType.Point) || node.Level > 1)
                ? node.Type == ObjectType.Point ? node.Ap : value
                : null;
            node.SppTotalValue = node.Level == 0 || node.Level == 1 && !string.IsNullOrEmpty(node.Sign)
                ? node.Type == ObjectType.Point ? value : value * node.Koe.GetValueOrDefault(1)
                : null;
        }
    }

    private static double? SumNullable(IEnumerable<double?> values)
    {
        var hasValue = false;
        var total = 0d;
        foreach (var value in values)
        {
            if (!value.HasValue) continue;
            hasValue = true;
            total += value.Value;
        }
        return hasValue ? total : null;
    }
}
