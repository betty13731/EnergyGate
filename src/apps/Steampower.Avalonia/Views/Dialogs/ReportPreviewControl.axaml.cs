using Avalonia;
using Avalonia.Controls;
using AvaloniaPdfiumViewer;
using DotPdfium.Abstractions;
using Steampower.Avalonia.ViewModels.Dialogs;

namespace Steampower.Avalonia.Views.Dialogs;

/// <summary>Загружает и освобождает PDF viewer при присоединении контрола к визуальному дереву.</summary>
public partial class ReportPreviewControl : UserControl
{
    private readonly PdfViewer pdfDocumentViewer;

    public ReportPreviewControl()
    {
        InitializeComponent();
        pdfDocumentViewer = this.FindControl<PdfViewer>("PdfDocumentViewer")
            ?? throw new InvalidOperationException("Не удалось создать PDF-предпросмотр.");
        AttachedToVisualTree += async (_, _) => await LoadPdfAsync();
        DetachedFromVisualTree += (_, _) => pdfDocumentViewer.Dispose();
    }

    private async Task LoadPdfAsync()
    {
        if (DataContext is not ReportPreviewViewModel viewModel || !viewModel.ShowPdfViewer) return;

        pdfDocumentViewer.PrintService = viewModel.PdfPrintService;
        try
        {
            await pdfDocumentViewer.LoadAsync(viewModel.PdfPath);
            pdfDocumentViewer.FitWidth();
            viewModel.SetPdfDocument(pdfDocumentViewer.Document as IPdfDocument);
        }
        catch (Exception exception)
        {
            viewModel.SetPdfLoadError(exception);
        }
    }
}
