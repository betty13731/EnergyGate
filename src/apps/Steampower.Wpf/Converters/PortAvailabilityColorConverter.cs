using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using EnergyGate.Common.Enums;

namespace Steampower.Wpf.Converters;

public class PortAvailabilityColorConverter : IValueConverter
{
    private static readonly SolidColorBrush AvailableBrush = CreateBrush(0x02, 0x7A, 0x48);
    private static readonly SolidColorBrush UnavailableBrush = CreateBrush(0xB4, 0x23, 0x18);
    private static readonly SolidColorBrush UnknownBrush = CreateBrush(0x66, 0x70, 0x85);

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is Status status
            ? status switch
            {
                Status.Success => AvailableBrush,
                Status.TimedOut or Status.Failed or Status.NotFound => UnavailableBrush,
                _ => UnknownBrush
            }
            : UnknownBrush;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        Binding.DoNothing;

    private static SolidColorBrush CreateBrush(byte red, byte green, byte blue)
    {
        var brush = new SolidColorBrush(Color.FromRgb(red, green, blue));
        brush.Freeze();
        return brush;
    }
}