namespace EnergyGate.Core.BusinessLogic.Contracts;

/// <summary>Сверка состава и настроек точек архива с текущим состоянием.</summary>
public record PointStateAuditReport(
    DateTime PeriodDate,
    string PeriodChoice,
    bool ArchiveFound,
    IReadOnlyList<PointStateAuditRow> Rows,
    DateTime CheckedAtUtc);

/// <summary>Одно изменение свойства точки учёта.</summary>
public record PointStateAuditRow(
    int PointId,
    string PointName,
    string Field,
    string ArchivedValue,
    string CurrentValue,
    bool IsWarning = false)
{
    public bool IsDifference => !IsWarning;
    public string Status => IsWarning ? "Предупреждение" : "Расхождение";
}
