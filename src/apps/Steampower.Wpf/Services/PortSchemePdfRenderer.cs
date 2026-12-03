using System.IO;
using System.Windows.Media.Imaging;
using EnergyGate.Clients.Common.Services.Steampower;

namespace Steampower.Wpf.Services;

internal static class PortSchemePdfRenderer
{
    public static RenderedSchemePage RenderPage()
    {
        var renderedPage = PortSchemePageRenderer.RenderPage();
        return new RenderedSchemePage(LoadImage(renderedPage.ImageData), renderedPage.Width, renderedPage.Height);
    }

    private static BitmapImage LoadImage(byte[] imageData)
    {
        using var stream = new MemoryStream(imageData);
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = stream;
        image.EndInit();
        image.Freeze();
        return image;
    }
}

internal record RenderedSchemePage(BitmapSource Image, double Width, double Height);