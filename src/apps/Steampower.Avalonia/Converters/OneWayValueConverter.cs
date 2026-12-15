using System.Globalization;
using Avalonia.Data;
using Avalonia.Data.Converters;

namespace Steampower.Avalonia.Converters;

public abstract class OneWayValueConverter : IValueConverter
{
    public abstract object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        BindingOperations.DoNothing;
}
