using System.Globalization;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Media;
using EnergyGate.Common.Enums;

namespace Steampower.Avalonia.Converters;

public class PortAvailabilityColorConverter : IValueConverter
{
    private static readonly IBrush AvailableBrush = new SolidColorBrush(Color.FromRgb(0x02, 0x7A, 0x48));
    private static readonly IBrush UnavailableBrush = new SolidColorBrush(Color.FromRgb(0xB4, 0x23, 0x18));
    private static readonly IBrush UnknownBrush = new SolidColorBrush(Color.FromRgb(0x66, 0x70, 0x85));

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is Status status
            ? status switch
            {
                Status.Success => AvailableBrush,
                Status.TimedOut or Status.Failed or Status.NotFound => UnavailableBrush,
                _ => UnknownBrush
            }
            : UnknownBrush;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        BindingOperations.DoNothing;
}
