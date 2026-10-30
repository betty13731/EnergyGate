using System.Globalization;

namespace EnergyGate.Clients.Common.Models;

public enum ReportProvider
{
    Pdf,
    Excel
}

public static class ReportProviderExtensions
{
    public static string FileExtension(this ReportProvider provider) => provider switch
    {
        ReportProvider.Pdf => ".pdf",
        ReportProvider.Excel => ".xlsx",
        _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, null)
    };
}

public sealed record ReportColumnDefinition(string Header, double Width, string? Format = null);

public enum ReportCellAlignment
{
    Left,
    Center,
    Right
}

public static class ReportColumnAlignment
{
    public static ReportCellAlignment GetAlignment(ReportColumnDefinition column)
    {
        if (column.Header is "ID/CA" or "Код 1С" or "ID" or "Родитель" or "Тип" or "Знак" or "type_id_t")
            return ReportCellAlignment.Center;

        if ((column.Format is { Length: > 0 } format && char.IsDigit(format[0]))
            || column.Header.EndsWith("кВт", StringComparison.Ordinal)
            || column.Header is "Начало" or "Конец" or "Показание" or "КП" or "КП × показание" or "К-т" or "Коэффициент"
                or "Счётчик" or "КП×сч." or "КП*сч." or "Архив" or "+/−" or "Расчёт")
            return ReportCellAlignment.Right;

        return ReportCellAlignment.Left;
    }
}

public sealed record ReportSheetDefinition(string Name, IReadOnlyList<ReportColumnDefinition> Columns);

public sealed record ReportLayout(string Id, string Title, IReadOnlyList<ReportSheetDefinition> Sheets);

public sealed record ReportSheetData(
    IReadOnlyList<IReadOnlyList<object?>> Rows,
    IReadOnlyList<ReportPreviewRow>? PreviewRows = null);

public sealed record ReportDocument(string LayoutId, IReadOnlyList<ReportSheetData> Sheets);

public sealed record ReportDestination(string FilePath, ReportProvider Provider);

public static class ReportCellFormatter
{
    public static string Format(object? value, string? format = null) => value switch
    {
        null => string.Empty,
        DateTime date => date.ToString(format ?? "yyyy-MM-dd", CultureInfo.CurrentCulture),
        DateOnly date => date.ToString(format ?? "yyyy-MM-dd", CultureInfo.CurrentCulture),
        IFormattable formattable => formattable.ToString(format, CultureInfo.CurrentCulture) ?? string.Empty,
        _ => value.ToString() ?? string.Empty
    };
}