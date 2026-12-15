using System.Globalization;

namespace EnergyGate.Clients.Common.Formatting.Steampower;

public static class NumberFormat
{
    public static int GetDecimalPlaces(object? parameter)
    {
        if (parameter is null || !int.TryParse(parameter.ToString(), out var decimals))
            return 0;

        return Math.Max(0, decimals);
    }

    public static string Format(object? value, int decimals, CultureInfo? culture = null)
    {
        if (value is null) return string.Empty;
        if (value is not IFormattable formattable) return value.ToString() ?? string.Empty;

        var numberFormat = (NumberFormatInfo)(culture ?? CultureInfo.CurrentCulture).NumberFormat.Clone();
        numberFormat.NumberGroupSeparator = " ";
        return formattable.ToString($"N{decimals}", numberFormat) ?? string.Empty;
    }
}
