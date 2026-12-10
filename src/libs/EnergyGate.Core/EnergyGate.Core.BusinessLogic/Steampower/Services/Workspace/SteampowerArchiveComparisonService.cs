using System.Globalization;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Services;

public class SteampowerArchiveComparisonService(
    ISteampowerWorkspaceDataService workspaceDataService) : ISteampowerArchiveComparisonService
{
    public IReadOnlyList<PointStateAuditRow> CompareArchivedPointState(
        IEnumerable<MeasurementNodeDto> archivedNodes,
        IEnumerable<SteampowerDevicePoint> currentPoints)
    {
        var currentById = currentPoints.ToDictionary(item => item.Point.Id);
        var rows = new List<PointStateAuditRow>();
        var archivedPoints = archivedNodes.Where(node => node.Type == ObjectType.Point
            && node.DocId is DocumentType.Points or DocumentType.None).ToList();
        var archivedPointIds = archivedPoints.Select(node => node.Id).ToHashSet();
        foreach (var archived in archivedPoints)
        {
            if (!currentById.TryGetValue(archived.Id, out var current))
            {
                rows.Add(new PointStateAuditRow(archived.Id, archived.Name, "Состояние", "есть в архиве", "точка отсутствует"));
                continue;
            }

            AddPointStateDifference(rows, archived, "Название", archived.Name, current.Point.Name ?? string.Empty);
            AddPointStateDifference(rows, archived, "CA", archived.Address, current.Point.Addr.ToString(CultureInfo.InvariantCulture));
            AddPointStateDifference(rows, archived, "Тип данных", archived.Data.ToString(), current.Point.Data.ToString());
            AddPointStateDifference(rows, archived, "Режим", archived.Auto, current.Point.Auto ? "r" : "w");
            AddPointStateDifference(rows, archived, "Порт", archived.ComPort, workspaceDataService.GetComPort(current));
            AddPointStateDifference(rows, archived, "КП", archived.Klf, current.Point.Klf);
            AddPointStateDifference(rows, archived, "Константа", archived.Cnst, current.Point.Cnst);
            AddPointStateDifference(rows, archived, "Коэффициент", archived.Coefficient, (double?)current.Point.K ?? 0);
        }
        foreach (var current in currentPoints.Where(item => !archivedPointIds.Contains(item.Point.Id)))
            rows.Add(new PointStateAuditRow(current.Point.Id, current.Point.Name ?? string.Empty, "Состояние", "точка отсутствует", "есть сейчас"));
        return rows;
    }

    public Dictionary<string, double?> CaptureAuditValues(MeasurementNodeDto node) =>
        GetStoredAuditValues(node).ToDictionary(item => item.Field, item => item.Value);

    public bool HasArchiveCalculationChanges(
        IEnumerable<MeasurementNodeDto> recalculated,
        IReadOnlyDictionary<int, Dictionary<string, double?>> archivedValues)
    {
        foreach (var node in recalculated)
        {
            if (!archivedValues.TryGetValue(node.Id, out var oldValues)) continue;
            var isPoint = node.Type == ObjectType.Point
                && node.DocId is DocumentType.Points or DocumentType.None;
            foreach (var (field, current) in GetAuditValues(node))
            {
                if (isPoint && field != "Accounting" && !CalculationAuditRow.IsPointPeriodMeasurementField(field)) continue;
                if (!oldValues.TryGetValue(field, out var saved)) continue;
                if (saved.HasValue != current.HasValue
                    || saved.HasValue && Math.Abs(saved.Value - current!.Value) > 0.000001)
                    return true;
            }
        }
        return false;
    }

    public IReadOnlyList<CalculationAuditRow> ComparePointPeriodMeasurements(
        IReadOnlyList<MeasurementNodeDto> nodes,
        IReadOnlyDictionary<int, Dictionary<string, double?>> archivedValues)
    {
        var rows = new List<CalculationAuditRow>();
        foreach (var node in nodes.Where(node => node.Type == ObjectType.Point
            && node.DocId is DocumentType.Points or DocumentType.None))
        {
            if (!archivedValues.TryGetValue(node.Id, out var savedValues)) continue;
            foreach (var (field, currentValue) in GetAuditValues(node))
            {
                var row = new CalculationAuditRow(node.Id, node.Name, node.DocId.ToString(), field, null, currentValue, null);
                if (!row.IsPointPeriodMeasurement || !savedValues.TryGetValue(field, out var archivedValue)) continue;
                rows.Add(row with
                {
                    ArchivedValue = archivedValue,
                    Difference = archivedValue.HasValue && currentValue.HasValue ? currentValue.Value - archivedValue.Value : null
                });
            }
        }
        return rows;
    }

    public IReadOnlyList<CalculationAuditRow> CompareRecalculatedValues(
        IEnumerable<MeasurementNodeDto> nodes,
        IReadOnlyDictionary<int, Dictionary<string, double?>> archivedValues)
    {
        var rows = new List<CalculationAuditRow>();
        foreach (var node in nodes)
        {
            if (!archivedValues.TryGetValue(node.Id, out var oldValues)) continue;
            foreach (var (field, newValue) in GetAuditValues(node))
            {
                if (!oldValues.TryGetValue(field, out var saved)) continue;
                var row = new CalculationAuditRow(
                    node.Id,
                    node.Name,
                    node.DocId.ToString(),
                    field,
                    saved,
                    newValue,
                    saved.HasValue && newValue.HasValue ? newValue.Value - saved.Value : null);
                if (!row.IsPointPeriodMeasurement)
                    rows.Add(row);
            }
        }
        return rows;
    }

    private static void AddPointStateDifference(
        ICollection<PointStateAuditRow> rows,
        MeasurementNodeDto archived,
        string field,
        string archivedValue,
        string currentValue)
    {
        if (!string.Equals(archivedValue, currentValue, StringComparison.Ordinal))
            rows.Add(new PointStateAuditRow(archived.Id, archived.Name, field, archivedValue, currentValue, IsWarning: true));
    }

    private static void AddPointStateDifference(
        ICollection<PointStateAuditRow> rows,
        MeasurementNodeDto archived,
        string field,
        double? archivedValue,
        double? currentValue)
    {
        if (archivedValue.HasValue == currentValue.HasValue
            && (!archivedValue.HasValue || Math.Abs(archivedValue.Value - currentValue!.Value) <= 0.000001)) return;
        rows.Add(new PointStateAuditRow(
            archived.Id,
            archived.Name,
            field,
            FormatAuditValue(archivedValue),
            FormatAuditValue(currentValue)));
    }

    private static IEnumerable<(string Field, double? Value)> GetStoredAuditValues(MeasurementNodeDto node)
    {
        if (node.Type == ObjectType.Point && node.DocId is DocumentType.Points or DocumentType.None)
        {
            if (node.Data == DataType.Power)
            {
                yield return ("PowerProfile", node.Accounting.HasValue ? node.Accounting.Value - node.ApC.GetValueOrDefault() : null);
                yield return ("PowerStart", node.Ap2);
                yield return ("PowerEnd", node.Ap3);
                yield return ("ApC", node.ApC);
            }
            else
            {
                yield return ("EnergyStart", node.Ap1);
                yield return ("EnergyEnd", node.Ap2);
            }
            yield return ("Accounting", node.Accounting);
        }
        else if (node.DocId == DocumentType.BalanceTemplate)
        {
            if (node.Type == ObjectType.Point) yield return ("Ap", node.Ap);
            yield return ("ApP", node.ApP);
            yield return ("ApPPlus", node.ApPPlus);
            yield return ("ApPMinus", node.ApPMinus);
            yield return ("BalP", node.BalP);
        }
        else if (node.DocId == DocumentType.SppTemplate)
            yield return ("ApP", node.ApP);
        else if (node.DocId == DocumentType.BalanceTotal)
            yield return ("ApP", node.ApP);
    }

    private static IEnumerable<(string Field, double? Value)> GetAuditValues(MeasurementNodeDto node)
    {
        if (node.Type == ObjectType.Point && node.DocId is DocumentType.Points or DocumentType.None)
        {
            if (node.Data == DataType.Power)
            {
                yield return ("PowerProfile", node.Ap1.GetValueOrDefault());
                yield return ("PowerStart", node.Ap2);
                yield return ("PowerEnd", node.Ap3);
                yield return ("ApC", node.ApC ?? 0);
            }
            else
            {
                yield return ("EnergyStart", node.Ap1);
                yield return ("EnergyEnd", node.Ap2);
            }
            yield return ("Accounting", node.Accounting);
        }
        else if (node.DocId == DocumentType.BalanceTemplate)
        {
            if (node.Type == ObjectType.Point) yield return ("Ap", node.Ap);
            yield return ("ApP", node.ApP);
            yield return ("ApPPlus", node.ApPPlus);
            yield return ("ApPMinus", node.ApPMinus);
            yield return ("BalP", node.BalP);
        }
        else if (node.DocId == DocumentType.SppTemplate)
        {
            if (node.Type == ObjectType.Point) yield return ("Ap", node.Ap);
            yield return ("ApP", node.ApP);
        }
        else if (node.DocId == DocumentType.BalanceTotal)
            yield return ("ApP", node.TotalValue);
    }

    private static string FormatAuditValue(double? value) =>
        value?.ToString("0.########", CultureInfo.InvariantCulture) ?? "∅";
}