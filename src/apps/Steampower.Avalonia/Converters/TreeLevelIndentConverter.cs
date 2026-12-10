using Avalonia;
using Avalonia.Data.Converters;
using System.Globalization;

namespace Steampower.Avalonia.Converters;

public class TreeLevelIndentConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var level = value is int treeLevel ? Math.Max(0, treeLevel) : 0;
        return new Thickness(level * 18, 0, 0, 0);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
