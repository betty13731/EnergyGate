using System.Globalization;
using System.Windows.Data;

namespace Steampower.Wpf.Converters;

public abstract class OneWayValueConverter : IValueConverter
{
    public abstract object? Convert(object value, Type targetType, object parameter, CultureInfo culture);

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        Binding.DoNothing;
}
