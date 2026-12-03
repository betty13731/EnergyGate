using System.Windows.Documents;
using CommunityToolkit.Mvvm.Input;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Abstractions.Interfaces.Steampower;
using EnergyGate.Clients.Common.ViewModels.Dialogs;
using Steampower.Wpf.Services;

namespace Steampower.Wpf.ViewModels.Dialogs;

/// <summary>Предоставляет документ предпросмотра и команды печати для WPF-диалога.</summary>
public partial class ReportPreviewViewModel : DialogViewModelBase
{
    private readonly Func<Task>? printReportAsync;
    private readonly IDialogService? dialogs;
    private readonly string? pdfPath;
    private readonly string? pdfTitle;
    private readonly int pdfPageCount;

    public IDocumentPaginatorSource Document { get; }
    public bool IsPdfPreview { get; }

    public ReportPreviewViewModel(string title, IDocumentPaginatorSource document, Func<Task> printReportAsync)
    {
        Title = $"Предпросмотр: {title}";
        Document = document;
        this.printReportAsync = printReportAsync;
        ConfigureWindow();
    }

    public ReportPreviewViewModel(string title, string pdfPath, IDialogService dialogs)
    {
        Title = $"Предпросмотр: {title}";
        this.pdfPath = pdfPath;
        pdfTitle = title;
        this.dialogs = dialogs;
        Document = WpfPdfPrintService.CreatePreviewDocument(pdfPath, out var pageCount);
        pdfPageCount = pageCount;
        IsPdfPreview = true;
        ConfigureWindow();
    }

    [RelayCommand]
    private Task PrintReportAsync() => printReportAsync?.Invoke() ?? Task.CompletedTask;

    [RelayCommand]
    private async Task PrintPdfCurrentPageAsync(int pageNumber)
    {
        if (pageNumber > 0)
            await PrintPdfPagesAsync(pageNumber, pageNumber);
    }

    [RelayCommand]
    private Task PrintPdfAllPagesAsync() => PrintPdfPagesAsync(1, pdfPageCount);

    private async Task PrintPdfPagesAsync(int firstPage, int lastPage)
    {
        if (pdfPath is null || pdfTitle is null || dialogs is null) return;

        try
        {
            WpfPdfPrintService.PrintPages(pdfPath, pdfTitle, firstPage, lastPage);
        }
        catch (Exception exception)
        {
            await dialogs.ShowWarningAsync("Печать PDF", $"Ошибка печати PDF: {exception.Message}");
        }
    }

    private void ConfigureWindow()
    {
        ShowOkButton = false;
        ShowCancelButton = false;
        CanResize = true;
        WindowWidth = 1100;
        WindowHeight = 750;
        MinWindowWidth = 800;
        MinWindowHeight = 560;
    }
}
