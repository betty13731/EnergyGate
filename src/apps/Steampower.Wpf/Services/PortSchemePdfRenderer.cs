using System.IO;
using System.Reflection;
using System.Windows.Media.Imaging;
using DotPdfium;
using EnergyGate.Clients.Common.ViewModels.Steampower;

namespace Steampower.Wpf.Services;

internal static class PortSchemePdfRenderer
{
    private const string ResourceName = "EnergyGate.Clients.Common.Resources.Схема предприятия.pdf";

    public static IReadOnlyList<RenderedSchemePage> RenderPages()
    {
        var assembly = typeof(PortWorkspaceViewModel).Assembly;
        using var stream = assembly.GetManifestResourceStream(ResourceName)
            ?? throw new FileNotFoundException($"Embedded PDF resource '{ResourceName}' was not found.");
        using var document = PdfiumServices.DocumentFactory.Open(stream);

        var pages = new List<RenderedSchemePage>(document.PageCount);
        for (var index = 0; index < document.PageCount; index++)
        {
            using var page = document.GetPage(index);
            var image = WpfPdfPrintService.RenderPage(page, 96);
            pages.Add(new RenderedSchemePage(image, page.WidthF * 96 / 72, page.HeightF * 96 / 72));
        }

        return pages;
    }
}

internal record RenderedSchemePage(BitmapSource Image, double Width, double Height);