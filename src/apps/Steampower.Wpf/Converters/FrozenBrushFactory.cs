using System.Windows.Media;

namespace Steampower.Wpf.Converters;

internal static class FrozenBrushFactory
{
    public static SolidColorBrush FromRgb(byte red, byte green, byte blue)
    {
        var brush = new SolidColorBrush(Color.FromRgb(red, green, blue));
        brush.Freeze();
        return brush;
    }
}
