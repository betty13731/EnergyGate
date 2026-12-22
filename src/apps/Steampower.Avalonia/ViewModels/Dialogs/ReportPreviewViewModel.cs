using Avalonia;
using AvaloniaPdfiumViewer;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.Input;
using DotPdfium.Abstractions;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Clients.Common.ViewModels.Dialogs;
using EnergyGate.Common.Enums;
using Steampower.Avalonia.Converters;
using Steampower.Avalonia.Services;

namespace Steampower.Avalonia.ViewModels.Dialogs;

/// <summary>Формирует модель табличного предпросмотра и команды печати PDF.</summary>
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
        WindowWidth = 1000;
        WindowHeight = 620;
        MinWindowWidth = 720;
        MinWindowHeight = 420;
    }

    /// <summary>Создает страницы табличного предпросмотра с форматированием и иконками дерева.</summary>
    private static IReadOnlyList<ReportPreviewPage> CreatePages(ReportLayout layout, ReportDocument document)
    {
        var pages = new List<ReportPreviewPage>();
        for (var sheetIndex = 0; sheetIndex < layout.Sheets.Count; sheetIndex++)
        {
            var sheet = layout.Sheets[sheetIndex];
            var headers = sheet.Columns.Select(column => new ReportPreviewCell(
                column.Header,
                Math.Max(55, column.Width),
                GetTextAlignment(ReportColumnAlignment.GetAlignment(column)),
                false,
                false,
                null,
                null,
                new Thickness(0))).ToArray();
            var items = CreateItems(document.Sheets[sheetIndex], sheet, headers);
            pages.Add(new ReportPreviewPage(sheet.Name, headers, items));
        }
        return pages;
    }

    private static IReadOnlyList<ReportPreviewItem> CreateItems(
        ReportSheetData data,
        ReportSheetDefinition sheet,
        IReadOnlyList<ReportPreviewCell> headers) =>
        data.Rows.Select((row, rowIndex) =>
        {
            var preview = data.PreviewRows?[rowIndex];
            var values = preview?.Values ?? row.Select((value, index) =>
                ReportCellFormatter.Format(value, sheet.Columns[index].Format)).ToArray();
            var cells = values.Select((value, columnIndex) =>
            {
                var hasTreeIconLayout = preview?.IconColumnIndex == columnIndex;
                var hasChildren = hasTreeIconLayout && preview!.HasChildren;
                return new ReportPreviewCell(
                    value,
                    headers[columnIndex].Width,
                    headers[columnIndex].TextAlignment,
                    hasTreeIconLayout,
                    hasChildren,
                    hasChildren ? TemplateNodeIconConverter.GetNodeIcon(string.Empty, isExpanded: true) : null,
                    hasTreeIconLayout ? TemplateNodeIconConverter.GetSignIcon(preview!.IconSign) : null,
                    new Thickness(hasTreeIconLayout ? Math.Max(0, preview!.TreeLevel) * 14 : 0, 0, 0, 0),
                    preview?.CompactTree == true,
                    preview?.TemplateNameLength,
                    preview?.CompactTree == true ? preview.TreeCellColor(sheet.Columns[columnIndex]) : "#4F4F4F");
            }).ToArray();
            return new ReportPreviewItem(cells);
        }).ToArray();

    private static TextAlignment GetTextAlignment(ReportCellAlignment alignment) => alignment switch
    {
        ReportCellAlignment.Center => TextAlignment.Center,
        ReportCellAlignment.Right => TextAlignment.Right,
        _ => TextAlignment.Left
    };
}

/// <summary>Страница табличного предпросмотра с заголовком, колонками и строками.</summary>
public record ReportPreviewPage(string Header, IReadOnlyList<ReportPreviewCell> Headers, IReadOnlyList<ReportPreviewItem> Rows);

/// <summary>Строка, составленная из ячеек предпросмотра.</summary>
public record ReportPreviewItem(IReadOnlyList<ReportPreviewCell> Cells);

/// <summary>Текстовая ячейка предпросмотра с иконками дерева, выравниванием и отступом.</summary>
public record ReportPreviewCell(
    string Text,
    double Width,
    TextAlignment TextAlignment,
    bool HasTreeIconLayout,
    bool HasChildren,
    Bitmap? FolderIcon,
    Bitmap? SignIcon,
    Thickness Indent,
    bool CompactTree = false,
    int? TemplateNameLength = null,
    string TextColor = "#4F4F4F")
{
    public string Label => TemplateNameLength is int length ? Text[..length] : Text;
    public string Details => TemplateNameLength is int length ? Text[length..] : string.Empty;
    public double IconAreaWidth => CompactTree ? 70 : double.NaN;
    public double IconAreaHeight => CompactTree ? 13 : 20;
    public bool HasFolderIcon => FolderIcon is not null;
    public bool HasSignIcon => SignIcon is not null;
}
