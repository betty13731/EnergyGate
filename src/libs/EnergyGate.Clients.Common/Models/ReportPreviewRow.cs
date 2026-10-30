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
