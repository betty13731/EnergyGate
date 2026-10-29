using EnergyGate.Clients.Common.Abstractions.Interfaces;
using SkiaSharp;

namespace EnergyGate.Clients.Common.Services;

public class PdfReportExportService : IReportPdfExportService
{
    public void ExportReport(string filePath, string title, IReadOnlyList<(string Header, double Width)> columns, IEnumerable<IReadOnlyList<string>> rows)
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
        using var document = SKDocument.CreatePdf(filePath);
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
            DrawRow(canvas, columns.Select(column => column.Header).ToArray(), columnWidths, margin, y, headerHeight, headerFill, headerFont, headerPaint, borderPaint);
            y += headerHeight;
            var firstRow = pageIndex * rowsPerPage;
            var endRow = Math.Min(reportRows.Length, firstRow + rowsPerPage);
            for (var rowIndex = firstRow; rowIndex < endRow; rowIndex++)
            {
                var fill = rowIndex % 2 == 0 ? whiteFill : stripeFill;
                DrawRow(canvas, reportRows[rowIndex], columnWidths, margin, y, rowHeight, fill, rowFont, rowPaint, borderPaint);
                y += rowHeight;
            }
            document.EndPage();
        }
        document.Close();
    }

    private static void DrawRow(SKCanvas canvas, IReadOnlyList<string> values, IReadOnlyList<float> widths, float left, float top, float height, SKPaint fill, SKFont font, SKPaint text, SKPaint border)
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
                canvas.DrawText(value, rect.Left + 4, rect.Top + height - 6, SKTextAlign.Left, font, text);
                canvas.Restore();
            }
            left += widths[index];
        }
    }
}