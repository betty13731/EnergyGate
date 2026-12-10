using System.Collections.Concurrent;
using ClosedXML.Excel;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Abstractions.Interfaces.Steampower;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Common.Enums;
using EnergyGate.Clients.Common.ViewModels.Steampower;
using SkiaSharp;

namespace EnergyGate.Clients.Common.Services.Steampower;

public class ExcelExportService : IReportExportService, IReportExporter
{
    private static readonly ConcurrentDictionary<string, byte[]> IconImages = new();

    public ReportProvider Provider => ReportProvider.Excel;

    public void Export(string filePath, ReportLayout layout, ReportDocument document)
    {
        ReportDocumentValidator.Validate(layout, document);
        using var workbook = new XLWorkbook();
        for (var sheetIndex = 0; sheetIndex < layout.Sheets.Count; sheetIndex++)
        {
            var sheetDefinition = layout.Sheets[sheetIndex];
            var sheetData = document.Sheets[sheetIndex];
            var sheet = workbook.Worksheets.Add(sheetDefinition.Name);
            var columns = sheetDefinition.Columns;
            WriteHeader(sheet, columns.Select(column => column.Header).ToArray());

            var rowNumber = 2;
            for (var rowIndex = 0; rowIndex < sheetData.Rows.Count; rowIndex++)
            {
                var values = sheetData.Rows[rowIndex];
                for (var columnIndex = 0; columnIndex < columns.Count; columnIndex++)
                {
                    var cell = sheet.Cell(rowNumber, columnIndex + 1);
                    SetValue(cell, values[columnIndex]);
                    if (!string.IsNullOrEmpty(columns[columnIndex].Format))
                        cell.Style.NumberFormat.Format = columns[columnIndex].Format;
                }
                if (sheetData.PreviewRows is { } previewRows)
                {
                    var preview = previewRows[rowIndex];
                    SetPreviewLabel(sheet, rowNumber, sheetData.Rows[rowIndex], preview);
                    AddPreviewIcon(sheet, rowNumber, previewRows[rowIndex]);
                }
                rowNumber++;
            }
            FormatSheet(sheet);
            for (var columnIndex = 0; columnIndex < columns.Count; columnIndex++)
                sheet.Column(columnIndex + 1).Width = Math.Clamp(columns[columnIndex].Width / 7, 8, 60);
        }
        workbook.SaveAs(filePath);
    }

    private static void AddPreviewIcon(IXLWorksheet sheet, int rowNumber, ReportPreviewRow preview)
    {
        if (preview.IconColumnIndex < 0 || preview.IconColumnIndex >= preview.Values.Count)
            return;

        var cell = sheet.Cell(rowNumber, preview.IconColumnIndex + 1);
        var treeLevel = Math.Max(0, preview.TreeLevel);
        cell.Style.Alignment.Indent = Math.Min(250, treeLevel * 2 + 3);

        var fileName = preview.IconSign switch
        {
            "+" => "add.png",
            "-" => "delete.png",
            "__" => "info.png",
            "" when preview.IsExpanded => "folder_open.ico",
            _ => "folder.ico"
        };
        using var pngStream = new MemoryStream(IconImages.GetOrAdd(fileName, LoadPngIcon), writable: false);
        sheet.AddPicture(pngStream)
            .MoveTo(cell, treeLevel * 14 + 2, 1)
            .WithSize(16, 16);
    }

    private static byte[] LoadPngIcon(string fileName)
    {
        using var stream = typeof(ExcelExportService).Assembly.GetManifestResourceStream($"EnergyGate.Clients.Common.Assets.{fileName}")
            ?? throw new InvalidOperationException($"Не найден ресурс иконки Excel: {fileName}.");
        using var bitmap = SKBitmap.Decode(stream)
            ?? throw new InvalidDataException($"Не удалось загрузить иконку Excel: {fileName}.");
        using var image = SKImage.FromBitmap(bitmap);
        using var png = image.Encode(SKEncodedImageFormat.Png, 100)
            ?? throw new InvalidDataException($"Не удалось подготовить иконку Excel: {fileName}.");
        return png.ToArray();
    }

    private static void SetPreviewLabel(IXLWorksheet sheet, int rowNumber, IReadOnlyList<object?> values, ReportPreviewRow preview)
    {
        if (preview.IconColumnIndex >= 0
            && preview.IconColumnIndex < preview.Values.Count
            && values[preview.IconColumnIndex] is string)
            sheet.Cell(rowNumber, preview.IconColumnIndex + 1).Value = preview.Values[preview.IconColumnIndex];
    }

    private static void SetPreviewLabel(IXLWorksheet sheet, int rowNumber, IReadOnlyList<string> values, ReportPreviewRow preview)
    {
        if (preview.IconColumnIndex >= 0 && preview.IconColumnIndex < preview.Values.Count)
            sheet.Cell(rowNumber, preview.IconColumnIndex + 1).Value = preview.Values[preview.IconColumnIndex];
    }

    public void ExportReport(string filePath, string sheetName, IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string>> rows)
    {
        ExportReportCore(filePath, sheetName, headers, rows, null);
    }

    public void ExportReport(string filePath, string sheetName, IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string>> rows, IEnumerable<ReportPreviewRow> previewRows)
    {
        ExportReportCore(filePath, sheetName, headers, rows, previewRows);
    }

    private static void ExportReportCore(string filePath, string sheetName, IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string>> rows, IEnumerable<ReportPreviewRow>? previewRows)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(sheetName);
        WriteHeader(sheet, headers.ToArray());
        var reportRows = rows.ToArray();
        var reportPreviewRows = previewRows?.ToArray();
        if (reportPreviewRows is not null && reportPreviewRows.Length != reportRows.Length)
            throw new InvalidDataException("Число строк предпросмотра не совпадает с числом строк отчёта Excel.");
        var rowNumber = 2;
        for (var rowIndex = 0; rowIndex < reportRows.Length; rowIndex++)
        {
            var values = reportRows[rowIndex];
            for (var column = 0; column < headers.Count; column++)
                sheet.Cell(rowNumber, column + 1).Value = column < values.Count ? values[column] : string.Empty;
            if (reportPreviewRows is not null)
            {
                SetPreviewLabel(sheet, rowNumber, values, reportPreviewRows[rowIndex]);
                AddPreviewIcon(sheet, rowNumber, reportPreviewRows[rowIndex]);
            }
            rowNumber++;
        }
        FormatSheet(sheet);
        workbook.SaveAs(filePath);
    }

    public void ExportPoints(string filePath, IEnumerable<WorkspaceNodeViewModel> points, IEnumerable<DailyMeasurementViewModel> dailyRows)
    {
        using var workbook = new XLWorkbook();
        var pointsSheet = workbook.Worksheets.Add("Приборы");
        WriteHeader(pointsSheet, "ID/CA", "Точка учета", "Начало, кВт", "Конец, кВт", "Счётчик, кВт", "КП", "КП*сч., кВт", "Архив, кВт", "+/−, кВт", "кВт/ч *24 *дн.", "кВт/ч", "К-т", "Расчёт, кВт", "Данные", "Порт");
        var pointRow = 2;
        foreach (var point in points)
        {
            pointsSheet.Cell(pointRow, 1).Value = point.IdAddressDisplay;
            pointsSheet.Cell(pointRow, 2).Value = point.Name;
            SetNumber(pointsSheet.Cell(pointRow, 3), point.StartReading);
            SetNumber(pointsSheet.Cell(pointRow, 4), point.EndReading);
            SetNumber(pointsSheet.Cell(pointRow, 5), point.MeterConsumption);
            SetNumber(pointsSheet.Cell(pointRow, 6), point.Klf);
            SetNumber(pointsSheet.Cell(pointRow, 7), point.KlfConsumption);
            SetNumber(pointsSheet.Cell(pointRow, 8), point.ArchiveProfile);
            SetNumber(pointsSheet.Cell(pointRow, 9), point.Difference);
            SetNumber(pointsSheet.Cell(pointRow, 10), point.ApC);
            SetNumber(pointsSheet.Cell(pointRow, 11), point.Cnst);
            SetNumber(pointsSheet.Cell(pointRow, 12), point.Coefficient);
            SetNumber(pointsSheet.Cell(pointRow, 13), point.CalculatedConsumption);
            pointsSheet.Cell(pointRow, 14).Value = point.DataShort;
            pointsSheet.Cell(pointRow, 15).Value = point.ComPort;
            pointRow++;
        }
        FormatSheet(pointsSheet);

        var dailySheet = workbook.Worksheets.Add("Расшифровка по дням");
        WriteHeader(dailySheet, "Дата", "Начало, кВт", "Конец, кВт", "Счётчик, кВт", "КП*сч., кВт", "Архив профиль, кВт", "+/−, кВт", "кВт/ч *24", "кВт/ч", "Расчёт, кВт");
        var dailyRow = 2;
        foreach (var item in dailyRows)
        {
            dailySheet.Cell(dailyRow, 1).Value = item.Date;
            dailySheet.Cell(dailyRow, 1).Style.DateFormat.Format = "yyyy-mm-dd";
            SetNumber(dailySheet.Cell(dailyRow, 2), item.StartValue);
            SetNumber(dailySheet.Cell(dailyRow, 3), item.EndValue);
            SetNumber(dailySheet.Cell(dailyRow, 4), item.MeterConsumption);
            SetNumber(dailySheet.Cell(dailyRow, 5), item.KlfConsumption);
            SetNumber(dailySheet.Cell(dailyRow, 6), item.ArchiveProfile);
            SetNumber(dailySheet.Cell(dailyRow, 7), item.Difference);
            SetNumber(dailySheet.Cell(dailyRow, 8), item.ConstantValue);
            SetNumber(dailySheet.Cell(dailyRow, 9), item.ConstantPerHour);
            SetNumber(dailySheet.Cell(dailyRow, 10), item.CalculatedConsumption);
            dailyRow++;
        }
        FormatSheet(dailySheet);
        workbook.SaveAs(filePath);
    }

    public void ExportTemplate(string filePath, string sheetName, IEnumerable<NodeViewModel> nodes)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(sheetName);
        WriteHeader(sheet, "Содержание");
        var row = 2;
        foreach (var (node, level) in FlattenTemplateTree(nodes))
        {
            var content = node is TemplateNodeViewModel template ? template.TemplateViewText : node.Name;
            sheet.Cell(row, 1).Value = content;
            AddPreviewIcon(sheet, row, new ReportPreviewRow([content], node.Sign, node.HasChildren, level));
            row++;
        }
        FormatSheet(sheet);
        workbook.SaveAs(filePath);
    }

    private static IEnumerable<(NodeViewModel Node, int Level)> FlattenTemplateTree(IEnumerable<NodeViewModel> roots)
    {
        foreach (var root in roots)
        {
            foreach (var item in FlattenTemplateNode(root, 0)) yield return item;
        }
    }

    private static IEnumerable<(NodeViewModel Node, int Level)> FlattenTemplateNode(NodeViewModel node, int level)
    {
        yield return (node, level);
        foreach (var child in node.Children)
        {
            foreach (var item in FlattenTemplateNode(child, level + 1)) yield return item;
        }
    }

    private static void WriteHeader(IXLWorksheet sheet, params string[] headers)
    {
        for (var column = 0; column < headers.Length; column++)
        {
            var cell = sheet.Cell(1, column + 1);
            cell.Value = headers[column];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.LightBlue;
        }
    }

    private static void SetNumber(IXLCell cell, double? value)
    {
        if (value.HasValue) cell.Value = value.Value;
    }

    private static void SetValue(IXLCell cell, object? value)
    {
        switch (value)
        {
            case null:
                cell.Value = string.Empty;
                break;
            case DateTime date:
                cell.Value = date;
                break;
            case DateOnly date:
                cell.Value = date.ToDateTime(TimeOnly.MinValue);
                break;
            case double number:
                cell.Value = number;
                break;
            case float number:
                cell.Value = number;
                break;
            case decimal number:
                cell.Value = (double)number;
                break;
            case int number:
                cell.Value = number;
                break;
            case long number:
                cell.Value = number;
                break;
            case bool boolean:
                cell.Value = boolean;
                break;
            default:
                cell.Value = Convert.ToString(value, System.Globalization.CultureInfo.CurrentCulture) ?? string.Empty;
                break;
        }
    }

    private static void FormatSheet(IXLWorksheet sheet)
    {
        sheet.SheetView.FreezeRows(1);
        sheet.RangeUsed()?.SetAutoFilter();
        sheet.ColumnsUsed().AdjustToContents();
    }
}
