using Avalonia.Media;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Clients.Common.Services;
using EnergyGate.Common.Enums;
using Steampower.Avalonia.ViewModels.Dialogs;
using Steampower.Avalonia.Services;
using ClosedXML.Excel;
using EnergyGate.Clients.Common.Services.Steampower;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class AvaloniaTemplateExportWorkflowTests
{
    [TestMethod]
    public void UnifiedCalculationPreviewAlignsNumericColumnsToRight()
    {
        var layout = new ReportLayoutProvider().Get("unified-calculation");
        var row = new object?[] { "Group", "1/2", "", 12d, 1.25d, 20d, 8d, 12d };
        var document = new ReportDocument(layout.Id, [new ReportSheetData([row])]);
        var preview = new ReportPreviewViewModel(layout, document, ReportProvider.Excel, "report.xlsx");
        var cells = preview.Pages[0].Rows[0].Cells;

        Assert.AreEqual(90d, preview.Pages[0].Headers[5].Width);
        Assert.AreEqual(90d, preview.Pages[0].Headers[6].Width);
        Assert.AreEqual(TextAlignment.Left, cells[0].TextAlignment);
        Assert.AreEqual(TextAlignment.Center, cells[1].TextAlignment);
        Assert.AreEqual(TextAlignment.Center, cells[2].TextAlignment);
        for (var column = 3; column < cells.Count; column++)
            Assert.AreEqual(TextAlignment.Right, cells[column].TextAlignment);
    }

    [TestMethod]
    public void UnifiedCalculationExcelUsesReducedCalculationColumnWidths()
    {
        var layout = new ReportLayoutProvider().Get("unified-calculation");
        var document = new ReportDocument(layout.Id,
        [
            new ReportSheetData([new object?[] { "Group", "1/2", "", 12d, 1.25d, 20d, 8d, 12d }])
        ]);
        var path = Path.Combine(Path.GetTempPath(), $"energygate-export-width-{Guid.NewGuid():N}.xlsx");
        try
        {
            new ExcelExportService().Export(path, layout, document);

            using var workbook = new XLWorkbook(path);
            var sheet = workbook.Worksheet(1);
            Assert.AreEqual(17d, sheet.Column(6).Width);
            Assert.AreEqual(17d, sheet.Column(7).Width);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [TestMethod]
    public async Task UnifiedCalculationKeepsNumericCellsAndAlignsPointAndGroup()
    {
        var exporter = new CapturingExporter();
        var workflow = new AvaloniaReportExportWorkflow(new ReportLayoutProvider(), [exporter], new CapturingDialogs());
        var document = new ReportDocument("unified-calculation", [new ReportSheetData(
            [["Group", "", "", null, null, 12, null, 12], ["Point", "5/2", "A", 12d, null, 12, null, null]],
            [new(["Group", "", "", "", "", "12", "", "12"], "+", true, 2),
             new(["Point", "5/2", "A", "12", "", "12", "", ""], "+", false, 2, IsPoint: true)])]);
        await workflow.SaveAndPreviewAsync(document);
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.xlsx");
        try
        {
            new ExcelExportService().Export(path, exporter.Layout!, exporter.Document!);
            using var book = new XLWorkbook(path);
            var sheet = book.Worksheet(1);
            Assert.AreEqual(4, sheet.Cell(2, 1).Style.Alignment.Indent);
            Assert.AreEqual(4, sheet.Cell(3, 1).Style.Alignment.Indent);
            Assert.AreEqual(XLColor.FromHtml("#000000"), sheet.Cell(2, 1).Style.Font.FontColor);
            for (var column = 1; column <= 8; column++)
                Assert.AreEqual(XLColor.FromHtml(column == 1 ? "#0574AF" : "#000000"), sheet.Cell(3, column).Style.Font.FontColor);
            var previewDocument = exporter.Document! with
            {
                Sheets = exporter.Document!.Sheets.Select(sheet => sheet with
                {
                    PreviewRows = sheet.PreviewRows?.Select(row => row with
                    {
                        IsExpanded = false,
                        IconSign = string.Empty
                    }).ToArray()
                }).ToArray()
            };
            var preview = new ReportPreviewViewModel(exporter.Layout!, previewDocument, ReportProvider.Excel, path);
            Assert.AreEqual("#000000", preview.Pages[0].Rows[0].Cells[0].TextColor);
            Assert.AreEqual("#0574AF", preview.Pages[0].Rows[1].Cells[0].TextColor);
            Assert.AreEqual("#000000", preview.Pages[0].Rows[1].Cells[1].TextColor);
            Assert.AreEqual(12d, sheet.Cell(3, 4).GetDouble());
            for (var column = 4; column <= 8; column++)
            {
                Assert.AreEqual(XLAlignmentHorizontalValues.Right, sheet.Cell(3, column).Style.Alignment.Horizontal);
                Assert.IsTrue(sheet.Cell(3, column).Style.NumberFormat.Format.EndsWith("_0", StringComparison.Ordinal));
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public async Task TemplateExportUsesOneContentColumnAndKeepsTreeDetails()
    {
        var layoutProvider = new ReportLayoutProvider();
        var exporter = new CapturingExporter();
        var dialogs = new CapturingDialogs();
        var workflow = new AvaloniaReportExportWorkflow(layoutProvider, [exporter], dialogs);
        var row = new object?[]
        {
            "42", "21", "      Meter [ID/CA:5/address, Point]", "Точка", "+", "5", "0", "", "1"
        };
        var preview = new ReportPreviewRow(
            ["42", "21", "Meter [ID/CA:5/address, Point]", "Точка", "+", "5", "0", "", "1"],
            "+",
            true,
            TreeLevel: 2,
            IconColumnIndex: 2,
            IsPoint: true,
            IsEmphasized: true);
        var document = new ReportDocument("balance-template", [new ReportSheetData([row], [preview])]);

        await workflow.SaveAndPreviewAsync(document);

        var exportedLayout = exporter.Layout ?? throw new AssertFailedException("Экспортёр не получил структуру отчёта.");
        var exportedDocument = exporter.Document ?? throw new AssertFailedException("Экспортёр не получил документ.");
        var exportedPreview = exportedDocument.Sheets[0].PreviewRows![0];
        Assert.AreEqual(1, exportedLayout.Sheets[0].Columns.Count);
        Assert.AreEqual("Содержание", exportedLayout.Sheets[0].Columns[0].Header);
        Assert.AreEqual(1, exportedDocument.Sheets[0].Rows[0].Count);
        Assert.AreEqual(
            "Meter [ID/CA:5/address, Point]    Type: Point | Node: 42 | Parent: 21",
            exportedDocument.Sheets[0].Rows[0][0]);
        Assert.AreEqual(0, exportedPreview.IconColumnIndex);
        Assert.AreEqual(2, exportedPreview.TreeLevel);
        Assert.IsTrue(exportedPreview.CompactTree);
        Assert.AreEqual(exportedDocument.Sheets[0].Rows[0][0], exportedPreview.Values[0]);
        Assert.IsTrue(exportedPreview.HasChildren);
        Assert.IsTrue(exportedPreview.HasSign);
        Assert.AreEqual(layoutProvider.Get("unified-calculation").Sheets[0].Columns.Count,
            workflow.Get("unified-calculation").Sheets[0].Columns.Count);
    }

    private sealed class CapturingExporter : IReportExporter
    {
        public ReportProvider Provider => ReportProvider.Excel;
        public ReportLayout? Layout { get; private set; }
        public ReportDocument? Document { get; private set; }

        public void Export(string filePath, ReportLayout layout, ReportDocument document)
        {
            Layout = layout;
            Document = document;
        }
    }

    private sealed class CapturingDialogs : IReportExportDialogService
    {
        public Task<ReportDestination?> SelectReportDestinationAsync(string title) =>
            Task.FromResult<ReportDestination?>(new ReportDestination("template.xlsx", ReportProvider.Excel));

        public Task ShowExportPreviewAsync(ReportLayout layout, ReportDocument document, ReportProvider provider, string outputPath) =>
            Task.CompletedTask;
    }
}
