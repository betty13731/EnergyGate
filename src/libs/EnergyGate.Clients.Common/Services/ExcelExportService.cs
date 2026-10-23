using ClosedXML.Excel;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.ViewModels.Steampower;


namespace EnergyGate.Clients.Common.Services;

public class ExcelExportService : ISteampowerReportExportService
{
    public void ExportReport(string filePath, string sheetName, IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string>> rows)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(sheetName);
        WriteHeader(sheet, headers.ToArray());
        var rowNumber = 2;
        foreach (var values in rows)
        {
            for (var column = 0; column < headers.Count; column++)
                sheet.Cell(rowNumber, column + 1).Value = column < values.Count ? values[column] : string.Empty;
            rowNumber++;
        }
        FormatSheet(sheet);
        workbook.SaveAs(filePath);
    }

    public void ExportPoints(string filePath, IEnumerable<WorkspaceNodeViewModel> points, IEnumerable<DailyMeasurementViewModel> dailyRows)
    {
        using var workbook = new XLWorkbook();
        var pointsSheet = workbook.Worksheets.Add("Приборы");
        WriteHeader(pointsSheet, "ID", "CA", "Точка учета", "Начало, кВт", "Конец, кВт", "Счётчик, кВт", "КП", "КП*сч., кВт", "Архив, кВт", "+/−, кВт", "кВт/ч *24 *дн.", "кВт/ч", "К-т", "Расчёт, кВт", "Данные", "Порт");
        var pointRow = 2;
        foreach (var point in points)
        {
            pointsSheet.Cell(pointRow, 1).Value = point.Id;
            pointsSheet.Cell(pointRow, 2).Value = point.Address;
            pointsSheet.Cell(pointRow, 3).Value = point.Name;
            SetNumber(pointsSheet.Cell(pointRow, 4), point.StartReading);
            SetNumber(pointsSheet.Cell(pointRow, 5), point.EndReading);
            SetNumber(pointsSheet.Cell(pointRow, 6), point.MeterConsumption);
            SetNumber(pointsSheet.Cell(pointRow, 7), point.Klf);
            SetNumber(pointsSheet.Cell(pointRow, 8), point.KlfConsumption);
            SetNumber(pointsSheet.Cell(pointRow, 9), point.ArchiveProfile);
            SetNumber(pointsSheet.Cell(pointRow, 10), point.Difference);
            SetNumber(pointsSheet.Cell(pointRow, 11), point.ApC);
            SetNumber(pointsSheet.Cell(pointRow, 12), point.Cnst);
            SetNumber(pointsSheet.Cell(pointRow, 13), point.Coefficient);
            SetNumber(pointsSheet.Cell(pointRow, 14), point.CalculatedConsumption);
            pointsSheet.Cell(pointRow, 15).Value = point.DataShort;
            pointsSheet.Cell(pointRow, 16).Value = point.ComPort;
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
        WriteHeader(sheet, "ID", "Родитель", "Содержание", "Тип", "Знак", "ID/CA", "type_id_t", "Код 1С", "Коэффициент");
        var row = 2;
        foreach (var (node, level) in FlattenTemplateTree(nodes))
        {
            sheet.Cell(row, 1).Value = node.Id;
            sheet.Cell(row, 2).Value = node.ParentId;
            sheet.Cell(row, 3).Value = $"{new string(' ', level * 4)}{node.Name}";
            sheet.Cell(row, 4).Value = node.TypeLabel;
            sheet.Cell(row, 5).Value = node.Sign;
            sheet.Cell(row, 6).Value = node.TypeId;
            sheet.Cell(row, 7).Value = node.TypeIdT;
            sheet.Cell(row, 8).Value = node.Code1C;
            SetNumber(sheet.Cell(row, 9), node.Koe);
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

    private static void FormatSheet(IXLWorksheet sheet)
    {
        sheet.SheetView.FreezeRows(1);
        sheet.RangeUsed()?.SetAutoFilter();
        sheet.ColumnsUsed().AdjustToContents();
    }
}
