using System.Globalization;
using System.Windows.Data;
using EnergyGate.Clients.Common.Formatting;

namespace Steampower.Wpf.Converters;

public class NumberFormatConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is null) return string.Empty;

        var decimals = parameter is null || !int.TryParse(parameter.ToString(), out var parsed)
            ? 0
            : Math.Max(0, parsed);
        return SteampowerNumberFormat.Format(value, decimals, culture);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        Binding.DoNothing;

    public static string Format(double? value, int decimals, CultureInfo? culture = null) =>
        SteampowerNumberFormat.Format(value, decimals, culture);

    public static string Format(object value, int decimals, CultureInfo? culture = null)
        => SteampowerNumberFormat.Format(value, decimals, culture);
}
