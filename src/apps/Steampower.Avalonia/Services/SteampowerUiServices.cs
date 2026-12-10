using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Abstractions.Interfaces.Steampower;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Clients.Common.Services.Steampower;

namespace Steampower.Avalonia.Services;

/// <summary>Связывает общие экспортные и диалоговые контракты с реализациями Avalonia.</summary>
public class SteampowerUiServices(
    IReportExportService exportService,
    IReportPdfExportService pdfExportService,
    IDialogService dialogs) : SteampowerUiServicesBase(exportService, pdfExportService, dialogs)
{
    public override Task ShowPreviewAsync(string title, IReadOnlyList<(string Header, double Width)> columns, IEnumerable<IReadOnlyList<string>> rows) =>
        throw new NotSupportedException("Табличный предпросмотр и печать отключены в Avalonia.");

    public override Task ShowPreviewWithIconsAsync(string title, IReadOnlyList<(string Header, double Width)> columns, IEnumerable<ReportPreviewRow> rows) =>
        throw new NotSupportedException("Табличный предпросмотр и печать отключены в Avalonia.");
}
