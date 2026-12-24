using System.Globalization;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Services;

public class ArchiveComparisonService(
    ISteampowerWorkspaceDataService workspaceDataService) : IArchiveComparisonService
{
    public static IReadOnlyList<PointStateAuditRow> CompareTemplates(
        IEnumerable<MeasurementNodeDto> archived, IEnumerable<MeasurementNodeDto> current, bool unified = false)
    {
        var sources = unified ? archived.Where(n => n.Type == ObjectType.Point &&
            n.DocId is DocumentType.Points or DocumentType.None).ToDictionary(n => n.Id) : null;
        var previous = archived.Where(n => n.DocId is DocumentType.BalanceTemplate or DocumentType.SppTemplate or DocumentType.BalanceTotal)
            .ToDictionary(n => n.Id);
        var templates = current.ToDictionary(n => n.Id);
        var changes = new List<PointStateAuditRow>();
        foreach (var node in templates.Values)
        {
            if (!previous.TryGetValue(node.Id, out var old))
            {
                changes.Add(new(node.Id, node.Name, "Строка", "отсутствует", "добавлена"));
                continue;
            }

            void Compare(string label, object? before, object? after, bool warning = false)
            {
                if (!Equals(before, after))
                    changes.Add(new(node.Id, node.Name, label, Display(before), Display(after), warning));
            }

            var inheritedName = sources != null && old.Type == ObjectType.Point && node.Type == ObjectType.Point
                && string.IsNullOrWhiteSpace(node.Name)
                && sources.TryGetValue(old.TypeId != 0 ? old.TypeId : old.TypeIdT, out var source)
                && old.Name == source.Name;
            if (!inheritedName) Compare("Название", old.Name, node.Name, true);
            Compare("Тип", old.Type, node.Type);
            Compare("Документ", old.DocId, node.DocId);
            Compare("Родитель", old.ParentId, node.ParentId);
            Compare("Знак", old.Sign, node.Sign);
            Compare("Точка", old.TypeId, node.TypeId);
            Compare("Точка шаблона", old.TypeIdT, node.TypeIdT);
            Compare("Коэффициент", old.Koe, node.Koe);
            Compare("Тег", old.Tag, node.Tag);
            Compare("Код 1С", old.Code1C, node.Code1C, true);
        }

        // Удалённую строку показываем у ближайшего сохранившегося родителя.
        var root = templates.Values.FirstOrDefault(n => n.ParentId == 0);
        foreach (var old in previous.Values.Where(n => !templates.ContainsKey(n.Id)))
        {
            var parent = old.ParentId;
            while (parent != 0 && !templates.ContainsKey(parent) && previous.TryGetValue(parent, out var ancestor))
                parent = ancestor.ParentId;
            var target = templates.GetValueOrDefault(parent) ?? root;
            changes.Add(new(target?.Id ?? old.Id, target?.Name ?? old.Name, $"Строка {old.Id}", old.Name, "удалена"));
        }
        return changes;

        static string Display(object? value) => string.IsNullOrEmpty(value?.ToString()) ? "нет данных" : value.ToString()!;
    }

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
            if (archived.Cnst.HasValue || current.Point.Cnst != 0)
                AddPointStateDifference(rows, archived, "Константа", archived.Cnst, current.Point.Cnst);
            AddPointStateDifference(rows, archived, "Коэффициент", archived.Coefficient, (double?)current.Point.K ?? 0);
        }
        foreach (var current in currentPoints.Where(item => !archivedPointIds.Contains(item.Point.Id)))
            rows.Add(new PointStateAuditRow(current.Point.Id, current.Point.Name ?? string.Empty, "Состояние", "точка отсутствует", "есть сейчас"));
        return rows;
    }

    public Dictionary<string, double?> CaptureAuditValues(MeasurementNodeDto node) =>
        GetAuditValues(node, asStoredSnapshot: true).ToDictionary(item => item.Field, item => item.Value);

    public (IReadOnlyList<CalculationAuditRow> Rows, bool HasCalculationChanges) CompareRecalculatedArchive(
        IEnumerable<MeasurementNodeDto> nodes,
        IReadOnlyDictionary<int, Dictionary<string, double?>> archivedValues)
    {
        var pointMeasurementRows = new List<CalculationAuditRow>();
        var recalculatedRows = new List<CalculationAuditRow>();
        var hasCalculationChanges = false;
        foreach (var node in nodes)
        {
            if (!archivedValues.TryGetValue(node.Id, out var oldValues)) continue;
            foreach (var (field, newValue) in GetAuditValues(node, asStoredSnapshot: false))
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
                if (row.IsPointPeriodMeasurement)
                    pointMeasurementRows.Add(row);
                else
                    recalculatedRows.Add(row);

                if ((!row.IsPoint || field == "Accounting" || CalculationAuditRow.IsPointPeriodMeasurementField(field))
                    && row.HasChanged)
                    hasCalculationChanges = true;
            }
        }
        pointMeasurementRows.AddRange(recalculatedRows);
        return (pointMeasurementRows, hasCalculationChanges);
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
            AuditValueFormatter.FormatAuditValue(archivedValue),
            AuditValueFormatter.FormatAuditValue(currentValue)));
    }

    /// <summary>
    /// Возвращает поля узла для сверки архива/расчёта. <paramref name="asStoredSnapshot"/> = true — значения,
    /// которые сохраняются как архивный baseline; false — заново пересчитанные значения для сравнения с baseline.
    /// </summary>
    private static IEnumerable<(string Field, double? Value)> GetAuditValues(MeasurementNodeDto node, bool asStoredSnapshot)
    {
        if (node.Type == ObjectType.Point && node.DocId is DocumentType.Points or DocumentType.None)
        {
            if (node.Data == DataType.Power)
            {
                yield return ("PowerProfile", asStoredSnapshot
                    ? node.Accounting.HasValue ? node.Accounting.Value - node.ApC.GetValueOrDefault() : null
                    : node.Ap1.GetValueOrDefault());
                yield return ("PowerStart", node.Ap2);
                yield return ("PowerEnd", node.Ap3);
                yield return ("ApC", asStoredSnapshot ? node.ApC : node.ApC ?? 0);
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
            if (!asStoredSnapshot && node.Type == ObjectType.Point) yield return ("Ap", node.Ap);
            yield return ("ApP", node.ApP);
        }
        else if (node.DocId == DocumentType.BalanceTotal)
            yield return ("ApP", asStoredSnapshot ? node.ApP : node.TotalValue);
    }

    }
