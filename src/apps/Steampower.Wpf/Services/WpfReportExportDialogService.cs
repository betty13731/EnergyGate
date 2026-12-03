using System.IO;
using System.Windows;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Abstractions.Interfaces.Steampower;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Clients.Common.ViewModels.Dialogs;
using EnergyGate.Common.Enums;
using Microsoft.Win32;
using Steampower.Wpf.ViewModels.Dialogs;

namespace Steampower.Wpf.Services;

public class WpfReportExportDialogService(IDialogService dialogs) : IReportExportDialogService
{
    public async Task<ReportDestination?> SelectReportDestinationAsync(string title)
    {
        var options = new ReportExportOptionsViewModel { Title = title };
        if (await dialogs.ShowDialogAsync(options) != true) return null;

        var provider = options.SelectedProviderOption.Provider;
        var extension = provider.FileExtension();
        var fileType = provider == ReportProvider.Pdf
            ? "PDF document (*.pdf)|*.pdf"
            : "Excel workbook (*.xlsx)|*.xlsx";
        var owner = Application.Current.MainWindow
            ?? throw new InvalidOperationException("Главное окно ещё не создано.");
        var saveDialog = new SaveFileDialog
        {
            Title = $"Сохранить отчёт: {title}",
            Filter = fileType,
            DefaultExt = extension,
            AddExtension = true,
            FileName = $"{title}{extension}",
            CheckPathExists = true
        };
        if (saveDialog.ShowDialog(owner) != true) return null;

        var path = saveDialog.FileName;
        if (!string.Equals(Path.GetExtension(path), extension, StringComparison.OrdinalIgnoreCase))
            path = Path.ChangeExtension(path, extension);

        return new ReportDestination(path, provider);
    }

    public async Task ShowExportPreviewAsync(ReportLayout layout, ReportDocument document, ReportProvider provider, string outputPath)
    {
        if (provider == ReportProvider.Excel)
        {
            await TreeReportPrintService.ShowPreviewAsync(
                layout,
                document,
                dialogs,
                message => dialogs.ShowWarningAsync("Предпросмотр отчёта", message));
            return;
        }

        await dialogs.ShowDialogAsync(new ReportPreviewViewModel(layout.Title, outputPath, dialogs));
    }
}
