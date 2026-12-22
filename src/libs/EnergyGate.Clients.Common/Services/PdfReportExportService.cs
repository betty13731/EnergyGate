using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Common.Enums;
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
            var sheetData = document.Sheets[sheetIndex];
            var title = layout.Sheets.Count == 1 ? layout.Title : $"{layout.Title} — {sheet.Name}";
            var rows = sheetData.Rows.Select((row, rowIndex) =>
            {
                var preview = sheetData.PreviewRows?[rowIndex];
                var values = preview?.Values ?? row
                    .Select((value, columnIndex) => ReportCellFormatter.Format(value, sheet.Columns[columnIndex].Format))
                    .ToArray();
                return new PdfReportRow(values, preview);
            });
            WriteReport(pdf, title, sheet.Columns, rows);
        }
        pdf.Close();
    }

    public void ExportReport(string filePath, string title, IReadOnlyList<(string Header, double Width)> columns, IEnumerable<IReadOnlyList<string>> rows)
    {
        using var document = SKDocument.CreatePdf(filePath);
        var reportColumns = columns.Select(column => new ReportColumnDefinition(column.Header, column.Width)).ToArray();
        WriteReport(document, title, reportColumns, rows.Select(row => new PdfReportRow(row, null)));
        document.Close();
    }

    private static void WriteReport(SKDocument document, string title, IReadOnlyList<ReportColumnDefinition> columns, IEnumerable<PdfReportRow> rows)
    {
        const float pageWidth = 842;
        const float pageHeight = 595;
        const float margin = 24;
        const float titleHeight = 34;
        const float headerHeight = 24;
        const float rowHeight = 20;
        var reportRows = rows.ToArray();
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
        using var icons = reportRows.Any(row => row.Preview is not null) ? new ReportIcons() : null;

        for (var pageIndex = 0; pageIndex < pageCount; pageIndex++)
        {
            var canvas = document.BeginPage(pageWidth, pageHeight);
            canvas.DrawText(title, margin, margin + 12, SKTextAlign.Left, titleFont, titlePaint);
            var y = margin + titleHeight;
            DrawRow(canvas, columns.Select(column => column.Header).ToArray(), columns, columnWidths, margin, y, headerHeight, headerFill, headerFont, headerPaint, borderPaint, false, null, null);
            y += headerHeight;
            var firstRow = pageIndex * rowsPerPage;
            var endRow = Math.Min(reportRows.Length, firstRow + rowsPerPage);
            for (var rowIndex = firstRow; rowIndex < endRow; rowIndex++)
            {
                var fill = rowIndex % 2 == 0 ? whiteFill : stripeFill;
                DrawRow(canvas, reportRows[rowIndex].Values, columns, columnWidths, margin, y, rowHeight, fill, rowFont, rowPaint, borderPaint, true, reportRows[rowIndex].Preview, icons);
                y += rowHeight;
            }
            document.EndPage();
        }
    }


    private static void DrawRow(SKCanvas canvas, IReadOnlyList<string> values, IReadOnlyList<ReportColumnDefinition> columns, IReadOnlyList<float> widths, float left, float top, float height, SKPaint fill, SKFont font, SKPaint text, SKPaint border, bool alignValues, ReportPreviewRow? preview, ReportIcons? icons)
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
                var textLeft = rect.Left + 4;
                var hasTreeCell = alignValues && icons is not null && preview?.IconColumnIndex == index;
                if (hasTreeCell)
                {
                    var compact = preview!.CompactTree;
                    var iconSize = Math.Min(compact ? 10 : 16, height - 4);
                    var iconLeft = textLeft + Math.Max(0, preview.TreeLevel) * (compact ? 10 : 14);
                    var iconTop = rect.MidY - iconSize / 2;
                    icons!.DrawTreeIcons(canvas, preview, iconLeft, iconTop, iconSize);
                    var iconSlots = 1 + (preview.HasChildren ? 1 : 0) + (preview.HasSign ? 1 : 0);
                    textLeft = iconLeft + iconSize * (compact ? 3 : iconSlots) + (compact ? 2 : 4);
                }
                var alignment = hasTreeCell ? ReportCellAlignment.Left : alignValues ? ReportColumnAlignment.GetAlignment(columns[index]) : ReportCellAlignment.Left;
                var maximumWidth = Math.Max(0, rect.Right - 4 - textLeft);
                while (value.Length > 0 && font.MeasureText(value) > maximumWidth)
                    value = value[..^1];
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
                    _ => textLeft
                };
                if (preview?.TemplateNameLength is int length)
                {
                    var split = Math.Min(length, value.Length);
                    var name = value[..split];
                    var original = text.Color;
                    text.Color = SKColor.Parse(preview.TemplateColor);
                    canvas.DrawText(name, textX, rect.Bottom - 6, SKTextAlign.Left, font, text);
                    text.Color = SKColors.Gray;
                    canvas.DrawText(value[split..], textX + font.MeasureText(name), rect.Bottom - 6, SKTextAlign.Left, font, text);
                    text.Color = original;
                }
                else
                {
                    var original = text.Color;
                    if (preview?.CompactTree == true)
                        text.Color = SKColor.Parse(preview.TreeCellColor(columns[index]));
                    canvas.DrawText(value, textX, rect.Top + height - 6, textAlignment, font, text);
                    text.Color = original;
                }
                canvas.Restore();
            }
            left += widths[index];
        }
    }

    private sealed record PdfReportRow(IReadOnlyList<string> Values, ReportPreviewRow? Preview);

    private sealed class ReportIcons : IDisposable
    {
        private readonly SKBitmap add = LoadBitmap("add.png");
        private readonly SKBitmap delete = LoadBitmap("delete.png");
        private readonly SKBitmap info = LoadBitmap("info.png");
        private readonly SKBitmap openFolder = LoadBitmap("folder_open.png");
        private readonly SKPaint arrowPaint = new() { Color = new SKColor(0x5E, 0x5E, 0x5E), IsAntialias = true };

        public void DrawTreeIcons(SKCanvas canvas, ReportPreviewRow row, float left, float top, float size)
        {
            if (row.HasChildren)
            {
                using var path = new SKPath();
                var scale = size / 20;
                path.MoveTo(left + 4 * scale, top + 4 * scale);
                path.LineTo(left + 16 * scale, top + 4 * scale);
                path.LineTo(left + 10 * scale, top + 16 * scale);
                path.Close();
                canvas.DrawPath(path, arrowPaint);
                canvas.DrawBitmap(openFolder, new SKRect(left + size, top, left + size * 2, top + size));
            }

            if (!row.HasSign) return;
            var sign = row.IconSign switch
            {
                "+" => add,
                "-" => delete,
                _ => info
            };
            var signLeft = left + size * (row.HasChildren ? 2 : 1);
            canvas.DrawBitmap(sign, new SKRect(signLeft, top, signLeft + size, top + size));
        }

        public void Dispose()
        {
            add.Dispose();
            delete.Dispose();
            info.Dispose();
            openFolder.Dispose();
            arrowPaint.Dispose();
        }

        private static SKBitmap LoadBitmap(string fileName)
        {
            using var stream = typeof(PdfReportExportService).Assembly.GetManifestResourceStream($"EnergyGate.Clients.Common.Assets.{fileName}")
                ?? throw new InvalidOperationException($"Не найден ресурс иконки PDF: {fileName}.");
            return SKBitmap.Decode(stream)
                ?? throw new InvalidDataException($"Не удалось загрузить иконку PDF: {fileName}.");
        }
    }
}
