using EnergyGate.Clients.Common.Models;

namespace EnergyGate.Clients.Common.Abstractions.Interfaces;

public interface IReportExporter
{
    ReportProvider Provider { get; }
    void Export(string filePath, ReportLayout layout, ReportDocument document);
}

public interface IReportLayoutProvider
{
    ReportLayout Get(string layoutId);
}

public interface IReportExportWorkflow
{
    Task<string?> SaveAndPreviewAsync(ReportDocument document);
}