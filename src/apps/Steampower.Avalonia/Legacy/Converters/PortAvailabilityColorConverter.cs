using System.Globalization;
using Avalonia.Media;
using EnergyGate.Clients.Common.Models.Steampower;
using EnergyGate.Common.Enums;

namespace Steampower.Avalonia.Converters;

public class PortAvailabilityColorConverter : OneWayValueConverter
{
    private static readonly IBrush AvailableBrush = new SolidColorBrush(Color.FromRgb(0x02, 0x7A, 0x48));
    private static readonly IBrush UnavailableBrush = new SolidColorBrush(Color.FromRgb(0xB4, 0x23, 0x18));
    private static readonly IBrush UnknownBrush = new SolidColorBrush(Color.FromRgb(0x66, 0x70, 0x85));

    public override object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var state = value is Status status
            ? PortAvailabilityClassifier.Classify(status)
            : PortAvailabilityState.Unknown;

        return state switch
        {
            PortAvailabilityState.Available => AvailableBrush,
            PortAvailabilityState.Unavailable => UnavailableBrush,
            _ => UnknownBrush
        };
    }
}
