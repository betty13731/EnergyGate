using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Abstractions.Interfaces.Steampower;
using EnergyGate.Clients.Common.Services.Steampower;

namespace Steampower.Avalonia.Services;

/// <summary>Связывает общие экспортные и диалоговые контракты с реализациями Avalonia.</summary>
public class SteampowerUiServices(
    IReportExportService exportService,
    IReportPdfExportService pdfExportService,
    IDialogService dialogs) : SteampowerUiServicesBase(exportService, pdfExportService, dialogs);
