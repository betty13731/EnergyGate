using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Models;
using SkiaSharp;

namespace EnergyGate.Clients.Common.Services;

public class PdfReportExportService : IReportPdfExportService, IReportExporter
{
    public ReportProvider Provider => ReportProvider.Pdf;

    public void Export(string filePath, ReportLayout layout, ReportDocument document)
    {
        ReportDocumentValidator.Validate(layout, document);
        using var pdf = SKDocument.CreatePdf(filePath);
        for (var sheetIndex = 0; sheetIndex < layout.Sheets.Count; sheetIndex++)
        {
            var sheet = layout.Sheets[sheetIndex];
            var title = layout.Sheets.Count == 1 ? layout.Title : $"{layout.Title} — {sheet.Name}";
            var rows = document.Sheets[sheetIndex].Rows.Select(row => (IReadOnlyList<string>)row
                .Select((value, columnIndex) => ReportCellFormatter.Format(value, sheet.Columns[columnIndex].Format))
                .ToArray());
            WriteReport(pdf, title, sheet.Columns, rows);
        }
        pdf.Close();
    }

    public void ExportReport(string filePath, string title, IReadOnlyList<(string Header, double Width)> columns, IEnumerable<IReadOnlyList<string>> rows)
    {
        using var document = SKDocument.CreatePdf(filePath);
        var reportColumns = columns.Select(column => new ReportColumnDefinition(column.Header, column.Width)).ToArray();
        WriteReport(document, title, reportColumns, rows);
        document.Close();
    }

    private static void WriteReport(SKDocument document, string title, IReadOnlyList<ReportColumnDefinition> columns, IEnumerable<IReadOnlyList<string>> rows)
    {
        const float pageWidth = 842;
        const float pageHeight = 595;
        const float margin = 24;
        const float titleHeight = 34;
        const float headerHeight = 24;
        const float rowHeight = 20;
        var reportRows = rows.Select(row => row.ToArray()).ToArray();
        var rowsPerPage = Math.Max(1, (int)((pageHeight - margin * 2 - titleHeight - headerHeight) / rowHeight));
        var pageCount = Math.Max(1, (int)Math.Ceiling(reportRows.Length / (double)rowsPerPage));
        var widthTotal = columns.Sum(column => Math.Max(1, column.Width));
        var columnWidths = columns.Select(column => (pageWidth - margin * 2) * (float)(Math.Max(1, column.Width) / widthTotal)).ToArray();
        using var titleFont = new SKFont(SKTypeface.FromFamilyName("Arial", SKFontStyle.Bold), 16);
        using var headerFont = new SKFont(SKTypeface.FromFamilyName("Arial", SKFontStyle.Bold), 8);
        using var rowFont = new SKFont(SKTypeface.FromFamilyName("Arial"), 8);
        using var titlePaint = new SKPaint { Color = new SKColor(79, 79, 79), IsAntialias = true };
        using var headerPaint = new SKPaint { Color = SKColors.White, IsAntialias = true };
        using var rowPaint = new SKPaint { Color = new SKColor(79, 79, 79), IsAntialias = true };
        using var borderPaint = new SKPaint { Color = new SKColor(221, 216, 205), StrokeWidth = 0.5f, Style = SKPaintStyle.Stroke };
        using var headerFill = new SKPaint { Color = new SKColor(5, 116, 175), Style = SKPaintStyle.Fill };
        using var stripeFill = new SKPaint { Color = new SKColor(243, 247, 250), Style = SKPaintStyle.Fill };
        using var whiteFill = new SKPaint { Color = SKColors.White, Style = SKPaintStyle.Fill };

        for (var pageIndex = 0; pageIndex < pageCount; pageIndex++)
        {
            var canvas = document.BeginPage(pageWidth, pageHeight);
            canvas.DrawText(title, margin, margin + 12, SKTextAlign.Left, titleFont, titlePaint);
            var y = margin + titleHeight;
            DrawRow(canvas, columns.Select(column => column.Header).ToArray(), columns, columnWidths, margin, y, headerHeight, headerFill, headerFont, headerPaint, borderPaint, false);
            y += headerHeight;
            var firstRow = pageIndex * rowsPerPage;
            var endRow = Math.Min(reportRows.Length, firstRow + rowsPerPage);
            for (var rowIndex = firstRow; rowIndex < endRow; rowIndex++)
            {
                var fill = rowIndex % 2 == 0 ? whiteFill : stripeFill;
                DrawRow(canvas, reportRows[rowIndex], columns, columnWidths, margin, y, rowHeight, fill, rowFont, rowPaint, borderPaint, true);
                y += rowHeight;
            }
            document.EndPage();
        }
    }

    private static void DrawRow(SKCanvas canvas, IReadOnlyList<string> values, IReadOnlyList<ReportColumnDefinition> columns, IReadOnlyList<float> widths, float left, float top, float height, SKPaint fill, SKFont font, SKPaint text, SKPaint border, bool alignValues)
    {
        for (var index = 0; index < widths.Count; index++)
        {
            var rect = new SKRect(left, top, left + widths[index], top + height);
            canvas.DrawRect(rect, fill);
            canvas.DrawRect(rect, border);
            if (index < values.Count)
            {
                canvas.Save();
                canvas.ClipRect(new SKRect(rect.Left + 4, rect.Top, rect.Right - 4, rect.Bottom));
                var value = values[index] ?? string.Empty;
                var maximumWidth = Math.Max(0, widths[index] - 8);
                while (value.Length > 0 && font.MeasureText(value) > maximumWidth)
                    value = value[..^1];
                var alignment = alignValues ? ReportColumnAlignment.GetAlignment(columns[index]) : ReportCellAlignment.Left;
                var textAlignment = alignment switch
                {
                    ReportCellAlignment.Center => SKTextAlign.Center,
                    ReportCellAlignment.Right => SKTextAlign.Right,
                    _ => SKTextAlign.Left
                };
                var textX = alignment switch
                {
                    ReportCellAlignment.Center => rect.MidX,
                    ReportCellAlignment.Right => rect.Right - 4,
                    _ => rect.Left + 4
                };
                canvas.DrawText(value, textX, rect.Top + height - 6, textAlignment, font, text);
                canvas.Restore();
            }
            left += widths[index];
        }
    }
}