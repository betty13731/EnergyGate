using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Common.Enums;

namespace EnergyGate.Clients.Common.Services;

public class ReportExportWorkflow(
    IReportLayoutProvider layoutProvider,
    IEnumerable<IReportExporter> exporterList,
    IReportExportDialogService dialogs) : IReportExportWorkflow
{
    private readonly IReadOnlyDictionary<ReportProvider, IReportExporter> exporters =
        exporterList.ToDictionary(exporter => exporter.Provider);

    public async Task<string?> SaveAndPreviewAsync(ReportDocument document)
    {
        var layout = layoutProvider.Get(document.LayoutId);
        ReportDocumentValidator.Validate(layout, document);
        var destination = await dialogs.SelectReportDestinationAsync(layout.Title);
        if (destination is null) return null;

        if (!exporters.TryGetValue(destination.Provider, out var exporter))
            throw new InvalidOperationException($"Экспортёр {destination.Provider} не зарегистрирован.");

        await Task.Run(() => exporter.Export(destination.FilePath, layout, document));
        await dialogs.ShowExportPreviewAsync(layout, document, destination.Provider, destination.FilePath);
        return destination.FilePath;
    }
}
