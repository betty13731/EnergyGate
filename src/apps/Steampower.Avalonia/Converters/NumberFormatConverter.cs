using System.Globalization;
using Avalonia.Data;
using Avalonia.Data.Converters;
using EnergyGate.Clients.Common.Formatting.Steampower;

namespace Steampower.Avalonia.Converters;

public class NumberFormatConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is null) return string.Empty;
        var decimals = parameter is null || !int.TryParse(parameter.ToString(), out var parsed)
            ? 0
            : Math.Max(0, parsed);
        return NumberFormat.Format(value, decimals, culture);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        BindingOperations.DoNothing;
}
