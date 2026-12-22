namespace EnergyGate.Core.BusinessLogic.Contracts;

/// <summary>Результат сверки архивного снимка с повторным расчётом периода.</summary>
public record CalculationAuditReport(
    DateTime PeriodDate,
    string PeriodChoice,
    bool ArchiveFound,
    IReadOnlyList<string> Process,
    IReadOnlyList<CalculationAuditRow> Rows,
    string? ReportPath = null,
    IReadOnlyList<PointStateAuditRow>? PointStateChanges = null)
{
    public IReadOnlyList<PointStateAuditRow> TemplateChanges { get; init; } = [];
}

/// <summary>Сравнение одного расчётного поля узла.</summary>
public record CalculationAuditRow(
    int NodeId,
    string NodeName,
    string DocumentType,
    string Field,
    double? ArchivedValue,
    double? RecalculatedValue,
    double? Difference)
{
    public bool HasChanged => Math.Abs(Difference.GetValueOrDefault()) > 0.000001
        || ArchivedValue.HasValue != RecalculatedValue.HasValue;

    public bool IsPoint => DocumentType is "Points" or "None";

    public bool IsPointPeriodMeasurement => IsPoint && IsPointPeriodMeasurementField(Field);

    public static bool IsPointPeriodMeasurementField(string field) =>
        field is "PowerProfile" or "PowerStart" or "PowerEnd" or "EnergyStart" or "EnergyEnd";

    public bool IsPointAccounting => IsPoint && Field == "Accounting";

    public bool IsWarning => HasChanged && IsPoint && !IsPointAccounting && !IsPointPeriodMeasurement;

    public bool IsDifference => HasChanged && !IsWarning;

    public string Status => !HasChanged ? "Совпадает" : IsWarning ? "Предупреждение" : "Расхождение";
}
