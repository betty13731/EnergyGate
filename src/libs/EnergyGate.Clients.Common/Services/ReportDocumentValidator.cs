using EnergyGate.Clients.Common.Models;

namespace EnergyGate.Clients.Common.Services;

public static class ReportDocumentValidator
{
    public static void Validate(ReportLayout layout, ReportDocument document)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(document);

        if (!string.Equals(layout.Id, document.LayoutId, StringComparison.Ordinal))
            throw new InvalidDataException($"Отчёт {document.LayoutId} не соответствует структуре {layout.Id}.");
        if (layout.Sheets.Count != document.Sheets.Count)
            throw new InvalidDataException($"Структура {layout.Id} ожидает листов: {layout.Sheets.Count}; получено: {document.Sheets.Count}.");

        for (var sheetIndex = 0; sheetIndex < layout.Sheets.Count; sheetIndex++)
        {
            var sheetData = document.Sheets[sheetIndex];
            var expectedColumns = layout.Sheets[sheetIndex].Columns.Count;
            foreach (var row in sheetData.Rows)
            {
                if (row.Count != expectedColumns)
                    throw new InvalidDataException($"В отчёте {layout.Id}, листе '{layout.Sheets[sheetIndex].Name}' строка содержит {row.Count} значений вместо {expectedColumns}.");
            }

            if (sheetData.PreviewRows is { } previewRows)
            {
                if (previewRows.Count != sheetData.Rows.Count)
                    throw new InvalidDataException($"В отчёте {layout.Id}, листе '{layout.Sheets[sheetIndex].Name}' число строк предпросмотра не совпадает с числом строк отчёта.");
                if (previewRows.Any(row => row.Values.Count != expectedColumns))
                    throw new InvalidDataException($"В отчёте {layout.Id}, листе '{layout.Sheets[sheetIndex].Name}' строка предпросмотра содержит неверное число значений.");
            }
        }
    }
}