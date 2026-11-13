using System.IO;
using System.Reflection;
using System.Windows.Media.Imaging;
using DotPdfium;
using EnergyGate.Clients.Common.ViewModels.Steampower;

namespace Steampower.Wpf.Services;

internal static class PortSchemePdfRenderer
{
    private const string ResourceName = "EnergyGate.Clients.Common.Resources.Схема предприятия.pdf";

    public static RenderedSchemePage RenderPage()
    {
        var assembly = typeof(PortWorkspaceViewModel).Assembly;
        using var stream = assembly.GetManifestResourceStream(ResourceName)
            ?? throw new FileNotFoundException($"Embedded PDF resource '{ResourceName}' was not found.");
        using var document = PdfiumServices.DocumentFactory.Open(stream);
        if (document.PageCount != 1)
            throw new InvalidDataException($"The port scheme PDF must contain exactly one page; found {document.PageCount}.");

        using var page = document.GetPage(0);
        var image = WpfPdfPrintService.RenderPage(page, 96);
        return new RenderedSchemePage(image, page.WidthF * 96 / 72, page.HeightF * 96 / 72);
    }
}

internal record RenderedSchemePage(BitmapSource Image, double Width, double Height);