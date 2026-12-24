namespace EnergyGate.Clients.Common.Models;

/// <summary>Строка и метаданные дерева для предпросмотра и экспорта отчета.</summary>
public sealed record ReportPreviewRow(
    IReadOnlyList<string> Values,
    string IconSign,
    bool IsExpanded,
    int TreeLevel = 0,
    int IconColumnIndex = 0,
    bool IsPoint = false,
    bool IsEmphasized = false)
{
    public bool HasChildren => IsExpanded;
    public bool CompactTree { get; init; }
    public bool MatchCalculationColors { get; init; }
    public int? TemplateNameLength { get; init; }
    public string TemplateColor => IsPoint ? "#0574AF" : "#4F4F4F";
    public string TreeCellColor(ReportColumnDefinition column) =>
        MatchCalculationColors
            ? column.Header == "Содержание" && IsPoint ? "#0574AF" : "#000000"
            : string.IsNullOrEmpty(column.Format) ? TemplateColor : "#000000";
    public bool HasSign => IconSign is "+" or "-" or "__";

    public string[] ToPdfValues()
    {
        var values = Values.ToArray();
        if (IconColumnIndex < 0 || IconColumnIndex >= values.Length)
            return values;

        var sign = IconSign switch { "+" => "+ ", "-" => "− ", "__" => "! ", _ => string.Empty };
        values[IconColumnIndex] = $"{new string(' ', Math.Max(0, TreeLevel) * 3)}{sign}{values[IconColumnIndex]}";
        return values;
    }
}
