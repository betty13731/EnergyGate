using System.Globalization;
using System.Text.Json;
using System.Windows;
using System.Windows.Data;
using EnergyGate.Core.BusinessLogic.Contracts;
using MapControl;

namespace Steampower.Wpf.Converters;

public sealed class CoordinatesToMapLocationConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is double[] { Length: 2 } coordinates)
            return new Location(coordinates[0], coordinates[1]);

        if (value is not string coordinatesJson)
            return DependencyProperty.UnsetValue;

        try
        {
            var geographicCoordinates = VirtualPortCoordinatesJson.Deserialize(coordinatesJson).Geographic;
            return geographicCoordinates is { Length: 2 }
                ? new Location(geographicCoordinates[0], geographicCoordinates[1])
                : DependencyProperty.UnsetValue;
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException)
        {
            return DependencyProperty.UnsetValue;
        }
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}