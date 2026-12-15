using System.Globalization;
using EnergyGate.Clients.Common.Formatting.Steampower;

namespace Steampower.Wpf.Converters;

public class NumberFormatConverter : OneWayValueConverter
{
    public override object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is null) return string.Empty;

        return NumberFormat.Format(value, NumberFormat.GetDecimalPlaces(parameter), culture);
    }

    public static string Format(double? value, int decimals, CultureInfo? culture = null) =>
        NumberFormat.Format(value, decimals, culture);

    public static string Format(object value, int decimals, CultureInfo? culture = null)
        => NumberFormat.Format(value, decimals, culture);
}
