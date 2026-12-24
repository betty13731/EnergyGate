using ClosedXML.Excel;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Clients.Common.Services;
using EnergyGate.Clients.Common.Services.Steampower;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class ReportTreeExportTests
{
    [TestMethod]
    public void CalculationColors_AreAppliedToContentInExcelAndPdf()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"energygate-calculation-colors-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var columns = new[]
            {
                new ReportColumnDefinition("Содержание", 300),
                new ReportColumnDefinition("ID/CA", 95),
                new ReportColumnDefinition("Баланс", 100, "0")
            };
            var layout = new ReportLayout("unified-calculation", "Расчёт",
                [new ReportSheetDefinition("Расчёт", columns)]);
            ReportPreviewRow[] previews =
            [
                new(["Группа", "", "10"], "", true) { CompactTree = true, MatchCalculationColors = true },
                new(["Точка", "261", "10"], "+", false, 1, IsPoint: true) { CompactTree = true, MatchCalculationColors = true }
            ];
            var document = new ReportDocument(layout.Id,
                [new ReportSheetData([["Группа", "", 10], ["Точка", "261", 10]], previews)]);

            Assert.AreEqual("#000000", previews[0].TreeCellColor(columns[0]));
            Assert.AreEqual("#0574AF", previews[1].TreeCellColor(columns[0]));
            Assert.AreEqual("#000000", previews[1].TreeCellColor(columns[1]));
            Assert.AreEqual("#000000", previews[1].TreeCellColor(columns[2]));

            var excelPath = Path.Combine(directory, "report.xlsx");
            new ExcelExportService().Export(excelPath, layout, document);
            using var workbook = new XLWorkbook(excelPath);
            var sheet = workbook.Worksheet(1);
            Assert.AreEqual(XLColor.FromHtml("#000000"), sheet.Cell(2, 1).Style.Font.FontColor);
            Assert.AreEqual(XLColor.FromHtml("#0574AF"), sheet.Cell(3, 1).Style.Font.FontColor);
            Assert.AreEqual(XLColor.FromHtml("#000000"), sheet.Cell(3, 2).Style.Font.FontColor);

            var pdfPath = Path.Combine(directory, "report.pdf");
            new PdfReportExportService().Export(pdfPath, layout, document);
            Assert.IsTrue(new FileInfo(pdfPath).Length > 0);
        }
        finally
        {
            File.Delete(Path.Combine(directory, "report.xlsx"));
            File.Delete(Path.Combine(directory, "report.pdf"));
            Directory.Delete(directory);
        }
    }

    [TestMethod]
    public void ExcelExport_AddsTreeArrowFolderAndSignPictures()
    {
        var path = Path.Combine(Path.GetTempPath(), $"energygate-tree-export-{Guid.NewGuid():N}.xlsx");
        try
        {
            var layout = CreateLayout("unified-template");
            var document = CreateDocument(layout.Id);

            new ExcelExportService().Export(path, layout, document);

            using var workbook = new XLWorkbook(path);
            Assert.AreEqual(6, workbook.Worksheet(1).Pictures.Count);
            var runs = workbook.Worksheet(1).Cell(4, 1).GetRichText().ToArray();
            Assert.AreEqual("leaf with sign    Type: Point", workbook.Worksheet(1).Cell(4, 1).GetString());
            Assert.AreEqual(XLColor.FromHtml("#0574AF"), runs[0].FontColor);
            Assert.AreEqual(XLColor.Gray, runs[1].FontColor);
            Assert.AreEqual(XLColor.FromHtml("#4F4F4F"), workbook.Worksheet(1).Cell(3, 1).GetRichText().First().FontColor);
            foreach (var row in Enumerable.Range(2, 4))
                Assert.AreEqual(2, workbook.Worksheet(1).Cell(row, 1).Style.Alignment.Indent);
            Assert.AreEqual(3, workbook.Worksheet(1).Cell(6, 1).Style.Alignment.Indent);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [TestMethod]
    public void PdfExport_RendersTreeIcons()
    {
        var path = Path.Combine(Path.GetTempPath(), $"energygate-tree-export-{Guid.NewGuid():N}.pdf");
        try
        {
            var layout = CreateLayout("unified-template");
            var document = CreateDocument(layout.Id);

            new PdfReportExportService().Export(path, layout, document);

            Assert.IsTrue(new FileInfo(path).Length > 0);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    private static ReportLayout CreateLayout(string id) => new(
        id,
        "Tree export test",
        [new ReportSheetDefinition("Tree", [new ReportColumnDefinition("Содержание", 300)])]);

    private static ReportDocument CreateDocument(string layoutId)
    {
        IReadOnlyList<IReadOnlyList<object?>> rows =
        [
            new object?[] { "group with sign" },
            new object?[] { "group" },
            new object?[] { "leaf with sign" },
            new object?[] { "leaf" },
            new object?[] { "nested" }
        ];
        IReadOnlyList<ReportPreviewRow> previewRows =
        [
            new(["group with sign"], "+", true) { CompactTree = true },
            new(["group    Type: Group"], string.Empty, true) { CompactTree = true, TemplateNameLength = 5 },
            new(["leaf with sign    Type: Point"], "-", false, IsPoint: true) { CompactTree = true, TemplateNameLength = 14 },
            new(["leaf"], string.Empty, false) { CompactTree = true },
            new(["nested"], string.Empty, false, 1) { CompactTree = true }
        ];
        return new ReportDocument(layoutId, [new ReportSheetData(rows, previewRows)]);
    }
}
