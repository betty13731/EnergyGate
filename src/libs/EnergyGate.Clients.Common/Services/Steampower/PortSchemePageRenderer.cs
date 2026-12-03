using DotPdfium;
using DotPdfium.Models;

namespace EnergyGate.Clients.Common.Services.Steampower;

public static class PortSchemePageRenderer
{
    private const string ResourceName = "EnergyGate.Clients.Common.Resources.Схема предприятия.pdf";

    public static RenderedPortSchemePage RenderPage()
    {
        var assembly = typeof(PortSchemePageRenderer).Assembly;
        using var stream = assembly.GetManifestResourceStream(ResourceName)
            ?? throw new FileNotFoundException($"Embedded PDF resource '{ResourceName}' was not found.");
        using var document = PdfiumServices.DocumentFactory.Open(stream);
        if (document.PageCount != 1)
            throw new InvalidDataException($"The port scheme PDF must contain exactly one page; found {document.PageCount}.");

        using var page = document.GetPage(0);
        var width = Math.Max(1, (int)Math.Ceiling(page.WidthF * 96 / 72));
        var height = Math.Max(1, (int)Math.Ceiling(page.HeightF * 96 / 72));
        using var imageStream = page.RenderStream(
            width, height, 1, 1, default,
            PdfRenderFlags.ForPrinting | PdfRenderFlags.Annotations);
        using var buffer = new MemoryStream();
        imageStream.CopyTo(buffer);
        return new RenderedPortSchemePage(buffer.ToArray(), page.WidthF * 96 / 72, page.HeightF * 96 / 72);
    }
}

public sealed record RenderedPortSchemePage(byte[] ImageData, double Width, double Height);
