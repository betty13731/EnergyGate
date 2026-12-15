using System.Globalization;
using EnergyGate.Clients.Common.Formatting.Steampower;

namespace Steampower.Avalonia.Converters;

public class NumberFormatConverter : OneWayValueConverter
{
    public override object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is null) return string.Empty;

        return NumberFormat.Format(value, NumberFormat.GetDecimalPlaces(parameter), culture);
    }
}
