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
    private static readonly byte[] ExpandedTreeArrow = CreateExpandedTreeArrow();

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
            var unifiedReport = layout.Id is "unified-template" or "unified-calculation";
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
                        cell.Style.NumberFormat.Format = layout.Id == "unified-calculation"
                            ? "#,##" + columns[columnIndex].Format + "_0"
                            : columns[columnIndex].Format;
                }
                if (sheetData.PreviewRows is { } previewRows)
                {
                    var preview = previewRows[rowIndex];
                    SetPreviewLabel(sheet, rowNumber, sheetData.Rows[rowIndex], preview);
                    AddPreviewIcon(sheet, rowNumber, preview, unifiedReport);
                }
                rowNumber++;
            }
            FormatSheet(sheet);
            if (unifiedReport)
                FormatUnifiedReport(sheet, columns, rowNumber - 1);
            if (sheetData.PreviewRows is { } previews)
            {
                for (var i = 0; i < previews.Count; i++)
                {
                    var preview = previews[i];
                    if (preview.CompactTree && layout.Id == "unified-calculation")
                    {
                        for (var column = 0; column < columns.Count; column++)
                            sheet.Cell(i + 2, column + 1).Style.Font.FontColor =
                                XLColor.FromHtml(preview.TreeCellColor(columns[column]));
                    }
                    if (preview.TemplateNameLength is not int length) continue;
                    var cell = sheet.Cell(i + 2, 1);
                    var value = preview.Values[0];
                    cell.Clear(XLClearOptions.Contents);
                    var rich = cell.CreateRichText();
                    rich.AddText(value[..length]).SetFontColor(XLColor.FromHtml(preview.TemplateColor));
                    rich.AddText(value[length..]).SetFontColor(XLColor.Gray);
                }
            }
            for (var columnIndex = 0; columnIndex < columns.Count; columnIndex++)
                sheet.Column(columnIndex + 1).Width = unifiedReport
                    ? columns[columnIndex].Width / 6 + (columns[columnIndex].Header == "Содержание" ? 18 : 2)
                    : Math.Clamp(columns[columnIndex].Width / 7, 8, 60);
        }
        workbook.SaveAs(filePath);
    }

    private static void FormatUnifiedReport(IXLWorksheet sheet, IReadOnlyList<ReportColumnDefinition> columns, int lastRow)
    {
        var table = sheet.Range(1, 1, lastRow, columns.Count);
        table.Style.Font.FontName = "Arial";
        table.Style.Font.FontSize = 10;
        table.Style.Font.FontColor = XLColor.FromHtml("#4F4F4F");
        table.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        table.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        table.Style.Border.InsideBorderColor = XLColor.FromHtml("#DDD8CD");
        var header = table.FirstRow();
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#0574AF");
        header.Style.Font.FontColor = XLColor.White;
        sheet.Rows(1, lastRow).Height = 16;
        if (lastRow < 2) return;
        for (var i = 0; i < columns.Count; i++)
        {
            var cells = sheet.Range(2, i + 1, lastRow, i + 1);
            cells.Style.Alignment.Horizontal = ReportColumnAlignment.GetAlignment(columns[i]) switch
            {
                ReportCellAlignment.Center => XLAlignmentHorizontalValues.Center,
                ReportCellAlignment.Right => XLAlignmentHorizontalValues.Right,
                _ => XLAlignmentHorizontalValues.Left
            };
        }
        for (var row = 3; row <= lastRow; row += 2)
            sheet.Range(row, 1, row, columns.Count).Style.Fill.BackgroundColor = XLColor.FromHtml("#F3F7FA");
        sheet.PageSetup.PageOrientation = XLPageOrientation.Landscape;
        sheet.PageSetup.FitToPages(1, 0);
        sheet.PageSetup.SetRowsToRepeatAtTop(1, 1);
    }

    private static void AddPreviewIcon(IXLWorksheet sheet, int rowNumber, ReportPreviewRow preview, bool unifiedReport = false)
    {
        if (preview.IconColumnIndex < 0 || preview.IconColumnIndex >= preview.Values.Count)
            return;

        var cell = sheet.Cell(rowNumber, preview.IconColumnIndex + 1);
        var treeLevel = Math.Max(0, preview.TreeLevel);
        var iconSlots = 1 + (preview.HasChildren ? 1 : 0) + (preview.HasSign ? 1 : 0);
        cell.Style.Alignment.Indent = Math.Min(250,
            preview.CompactTree ? treeLevel + 2 :
            unifiedReport ? treeLevel + iconSlots + 1 : treeLevel * 2 + iconSlots * 2 + 1);

        var size = preview.CompactTree ? 12 : 16;
        var iconOffset = treeLevel * (preview.CompactTree ? 21 : 14) + 2;
        if (preview.HasChildren)
        {
            AddPreviewPicture(sheet, cell, ExpandedTreeArrow, iconOffset, size);
            AddPreviewPicture(sheet, cell, IconImages.GetOrAdd("folder_open.png", LoadPngIcon), iconOffset + size, size);
        }

        if (preview.HasSign)
        {
            var signIcon = preview.IconSign switch
            {
                "+" => "add.png",
                "-" => "delete.png",
                _ => "info.png"
            };
            AddPreviewPicture(sheet, cell, IconImages.GetOrAdd(signIcon, LoadPngIcon), iconOffset + (preview.HasChildren ? 2 : 1) * size, size);
        }
    }

    private static void AddPreviewPicture(IXLWorksheet sheet, IXLCell cell, byte[] image, int xOffset, int size)
    {
        using var pngStream = new MemoryStream(image, writable: false);
        sheet.AddPicture(pngStream).MoveTo(cell, xOffset, (18 - size) / 2).WithSize(size, size);
    }

    private static byte[] CreateExpandedTreeArrow()
    {
        using var bitmap = new SKBitmap(20, 20, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        using var path = new SKPath();
        path.MoveTo(4, 4);
        path.LineTo(16, 4);
        path.LineTo(10, 16);
        path.Close();
        using var paint = new SKPaint
        {
            Color = new SKColor(0x5E, 0x5E, 0x5E),
            IsAntialias = true,
            Style = SKPaintStyle.Fill
        };
        canvas.DrawPath(path, paint);
        using var image = SKImage.FromBitmap(bitmap);
        using var png = image.Encode(SKEncodedImageFormat.Png, 100)
            ?? throw new InvalidDataException("Не удалось подготовить значок раскрытия для Excel.");
        return png.ToArray();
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
        foreach (var (node, level) in TemplateTreeTraversal.Flatten(nodes))
        {
            var content = node is TemplateNodeViewModel template ? template.TemplateViewText : node.Name;
            sheet.Cell(row, 1).Value = content;
            AddPreviewIcon(sheet, row, new ReportPreviewRow([content], node.Sign, node.HasChildren, level));
            row++;
        }
        FormatSheet(sheet);
        workbook.SaveAs(filePath);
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
