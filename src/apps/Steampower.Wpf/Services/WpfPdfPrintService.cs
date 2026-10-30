using System.Windows;
using System.Windows.Documents;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DotPdfium;
using DotPdfium.Abstractions;
using DotPdfium.Models;
using System.Printing;

namespace Steampower.Wpf.Services;

internal static class WpfPdfPrintService
{
    public static FixedDocument CreatePreviewDocument(string pdfPath, out int pageCount)
    {
        using var document = PdfiumServices.DocumentFactory.Open(pdfPath);
        pageCount = document.PageCount;
        var fixedDocument = new FixedDocument();
        for (var index = 0; index < document.PageCount; index++)
        {
            using var page = document.GetPage(index);
            var image = RenderPage(page, 96);
            var pageSize = new Size(page.WidthF * 96 / 72, page.HeightF * 96 / 72);
            var fixedPage = new FixedPage { Width = pageSize.Width, Height = pageSize.Height };
            fixedPage.Children.Add(new Image
            {
                Source = image,
                Width = pageSize.Width,
                Height = pageSize.Height,
                Stretch = Stretch.Fill
            });
            fixedPage.Measure(pageSize);
            fixedPage.Arrange(new Rect(pageSize));
            fixedDocument.Pages.Add(new PageContent { Child = fixedPage });
        }

        return fixedDocument;
    }

    public static bool PrintPages(string pdfPath, string title, int firstPage, int lastPage)
    {
        using var document = PdfiumServices.DocumentFactory.Open(pdfPath);
        if (firstPage < 1 || lastPage < firstPage || lastPage > document.PageCount)
            throw new ArgumentOutOfRangeException(nameof(firstPage), "Диапазон страниц PDF выходит за границы документа.");

        using var firstPdfPage = document.GetPage(firstPage - 1);
        var dialog = new PrintDialog();
        var ticket = dialog.PrintTicket ?? new PrintTicket();
        ticket.PageMediaSize = new PageMediaSize(PageMediaSizeName.ISOA4);
        ticket.PageOrientation = firstPdfPage.WidthF > firstPdfPage.HeightF
            ? PageOrientation.Landscape
            : PageOrientation.Portrait;
        dialog.PrintTicket = ticket;
        if (dialog.ShowDialog() != true) return false;

        var pageSize = new Size(dialog.PrintableAreaWidth, dialog.PrintableAreaHeight);
        var paginator = new PdfDocumentPaginator(
            document,
            firstPage,
            lastPage,
            pageSize,
            300);
        dialog.PrintDocument(paginator, title);
        return true;
    }

    internal static BitmapImage RenderPage(IPdfPage page, double dpi)
    {
        var width = Math.Max(1, (int)Math.Ceiling(page.WidthF * dpi / 72));
        var height = Math.Max(1, (int)Math.Ceiling(page.HeightF * dpi / 72));
        using var stream = page.RenderStream(
            width,
            height,
            1,
            1,
            default,
            PdfRenderFlags.ForPrinting | PdfRenderFlags.Annotations);
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = stream;
        image.EndInit();
        image.Freeze();
        return image;
    }
}

internal class PdfDocumentPaginator : DocumentPaginator, IDocumentPaginatorSource
{
    private const double Margin = 24;
    private readonly IPdfDocument document;
    private readonly int firstPage;
    private readonly int lastPage;
    private readonly double renderDpi;
    private Size pageSize;

    public PdfDocumentPaginator(IPdfDocument document, int firstPage, int lastPage, Size pageSize, double renderDpi)
    {
        this.document = document;
        this.firstPage = firstPage;
        this.lastPage = lastPage;
        this.pageSize = pageSize;
        this.renderDpi = renderDpi;
    }

    public override bool IsPageCountValid => true;
    public override int PageCount => lastPage - firstPage + 1;

    public override Size PageSize
    {
        get => pageSize;
        set => pageSize = value;
    }

    public override IDocumentPaginatorSource Source => this;
    public DocumentPaginator DocumentPaginator => this;

    public override DocumentPage GetPage(int pageNumber)
    {
        if (pageNumber < 0 || pageNumber >= PageCount)
            return DocumentPage.Missing;

        using var page = document.GetPage(firstPage + pageNumber - 1);
        var image = WpfPdfPrintService.RenderPage(page, renderDpi);

        var bounds = new Rect(Margin, Margin, Math.Max(1, pageSize.Width - Margin * 2), Math.Max(1, pageSize.Height - Margin * 2));
        var scale = Math.Min(bounds.Width / image.PixelWidth, bounds.Height / image.PixelHeight);
        var imageWidth = image.PixelWidth * scale;
        var imageHeight = image.PixelHeight * scale;
        var destination = new Rect(
            bounds.Left + (bounds.Width - imageWidth) / 2,
            bounds.Top + (bounds.Height - imageHeight) / 2,
            imageWidth,
            imageHeight);
        var visual = new DrawingVisual();
        using (var drawing = visual.RenderOpen())
            drawing.DrawImage(image, destination);

        return new DocumentPage(visual, pageSize, new Rect(pageSize), new Rect(pageSize));
    }
}
