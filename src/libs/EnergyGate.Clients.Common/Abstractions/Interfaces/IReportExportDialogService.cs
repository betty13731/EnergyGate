using EnergyGate.Clients.Common.Models;
using EnergyGate.Common.Enums;

namespace EnergyGate.Clients.Common.Abstractions.Interfaces;

public interface IReportExportDialogService
{
    Task<ReportDestination?> SelectReportDestinationAsync(string title);
    Task ShowExportPreviewAsync(ReportLayout layout, ReportDocument document, ReportProvider provider, string outputPath);
}
