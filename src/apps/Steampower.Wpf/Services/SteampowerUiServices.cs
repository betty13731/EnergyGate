using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Abstractions.Interfaces.Steampower;
using EnergyGate.Clients.Common.Services.Steampower;

namespace Steampower.Wpf.Services;

/// <summary>Связывает общие экспортные и диалоговые контракты с реализациями WPF.</summary>
public class SteampowerUiServices(
    IReportExportService exportService,
    IReportPdfExportService pdfExportService,
    IDialogService dialogService) : SteampowerUiServicesBase(exportService, pdfExportService, dialogService);
