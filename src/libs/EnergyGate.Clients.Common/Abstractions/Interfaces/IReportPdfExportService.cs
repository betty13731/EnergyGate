namespace EnergyGate.Clients.Common.Abstractions.Interfaces;

/// <summary>Формирует PDF-документ из колонок и строк отчета.</summary>
public interface IReportPdfExportService
{
    void ExportReport(string filePath, string title, IReadOnlyList<(string Header, double Width)> columns, IEnumerable<IReadOnlyList<string>> rows);
}
