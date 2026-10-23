using System.Globalization;
using System.Windows.Data;

namespace Steampower.Wpf.Converters;

public class NumberFormatConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is null) return string.Empty;

        var decimals = parameter is null || !int.TryParse(parameter.ToString(), out var parsed)
            ? 0
            : Math.Max(0, parsed);
        return Format(value, decimals, culture);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        Binding.DoNothing;

    public static string Format(double? value, int decimals, CultureInfo? culture = null) =>
        value.HasValue ? Format(value.Value, decimals, culture) : string.Empty;

    public static string Format(object value, int decimals, CultureInfo? culture = null)
    {
        if (value is not IFormattable formattable) return value.ToString() ?? string.Empty;

        var numberFormat = (culture ?? CultureInfo.CurrentCulture).NumberFormat.Clone() as NumberFormatInfo
            ?? new NumberFormatInfo();
        numberFormat.NumberGroupSeparator = " ";
        return formattable.ToString($"N{decimals}", numberFormat) ?? string.Empty;
    }
}
