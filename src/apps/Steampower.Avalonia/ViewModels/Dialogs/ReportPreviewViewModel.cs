using AvaloniaPdfiumViewer;
using CommunityToolkit.Mvvm.Input;
using DotPdfium.Abstractions;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Clients.Common.ViewModels.Dialogs;
using Steampower.Avalonia.Services;

namespace Steampower.Avalonia.ViewModels.Dialogs;

public partial class ReportPreviewViewModel : DialogViewModelBase
{
    private IPdfDocument? pdfDocument;

    private string status = string.Empty;
    public string PreviewFormat { get; }
    public string PdfPath { get; }
    public IReadOnlyList<ReportPreviewPage> Pages { get; }
    public bool ShowPdfViewer { get; }
    public bool ShowTabularPreview => !ShowPdfViewer;
    public IPdfPrintService? PdfPrintService { get; }

    public string Status
    {
        get => status;
        set => SetProperty(ref status, value);
    }

    public ReportPreviewViewModel(ReportLayout layout, ReportDocument document, ReportProvider provider, string outputPath)
    {
        Title = layout.Title;
        PreviewFormat = provider == ReportProvider.Pdf ? "Предпросмотр PDF" : "Предпросмотр Excel";
        PdfPath = outputPath;
        ShowPdfViewer = provider == ReportProvider.Pdf;
        Pages = ShowPdfViewer ? [] : CreatePages(layout, document);
        PdfPrintService = ShowPdfViewer ? new AvaloniaPdfPrintService(outputPath, layout.Title) : null;
        status = $"Сохранено: {outputPath}";
        ConfigureWindow();
    }

    public void SetPdfDocument(IPdfDocument? document) => pdfDocument = document;

    public void SetPdfLoadError(Exception exception) => Status = $"Ошибка открытия PDF: {exception.Message}";

    [RelayCommand]
    private async Task PrintCurrentPdfPageAsync(int pageIndex)
    {
        if (pdfDocument is null)
        {
            Status = "PDF ещё не загружен.";
            return;
        }

        await PrintPdfPagesAsync(pageIndex + 1, pageIndex + 1);
    }

    [RelayCommand]
    private async Task PrintAllPdfPagesAsync()
    {
        if (pdfDocument is null)
        {
            Status = "PDF ещё не загружен.";
            return;
        }

        await PrintPdfPagesAsync(1, pdfDocument.PageCount);
    }

    private async Task PrintPdfPagesAsync(int firstPage, int lastPage)
    {
        if (pdfDocument is null || PdfPrintService is not AvaloniaPdfPrintService printService)
        {
            Status = "PDF ещё не загружен.";
            return;
        }

        try
        {
            await printService.PrintPagesAsync(pdfDocument, firstPage, lastPage, CancellationToken.None);
            Status = firstPage == lastPage
                ? $"Страница {firstPage} отправлена на печать."
                : $"Страницы {firstPage}–{lastPage} отправлены на печать.";
        }
        catch (OperationCanceledException)
        {
            Status = "Печать отменена.";
        }
        catch (Exception exception)
        {
            Status = $"Ошибка печати: {exception.Message}";
        }
    }

    private void ConfigureWindow()
    {
        ShowOkButton = false;
        ShowCancelButton = false;
        CanResize = true;
        WindowWidth = 1200;
        WindowHeight = 740;
        MinWindowWidth = 720;
        MinWindowHeight = 420;
    }

    private static IReadOnlyList<ReportPreviewPage> CreatePages(ReportLayout layout, ReportDocument document)
    {
        var pages = new List<ReportPreviewPage>();
        for (var sheetIndex = 0; sheetIndex < layout.Sheets.Count; sheetIndex++)
        {
            var sheet = layout.Sheets[sheetIndex];
            var items = CreateItems(document.Sheets[sheetIndex], sheet);
            pages.Add(new ReportPreviewPage(sheet.Name, sheet.Columns, items));
        }
        return pages;
    }

    private static IReadOnlyList<ReportPreviewItem> CreateItems(ReportSheetData data, ReportSheetDefinition sheet) =>
        data.Rows.Select(row => new ReportPreviewItem(row.Select((value, index) =>
            ReportCellFormatter.Format(value, sheet.Columns[index].Format)).ToArray())).ToArray();
}

public record ReportPreviewPage(string Header, IReadOnlyList<ReportColumnDefinition> Columns, IReadOnlyList<ReportPreviewItem> Rows);

public record ReportPreviewItem(IReadOnlyList<string> Values);
