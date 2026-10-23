using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using EnergyGate.Clients.Common.ViewModels.Steampower;

namespace Steampower.Wpf.Converters;

public class InverseBooleanConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is bool b ? !b : false;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is bool b ? !b : false;
}

public class TreeExpandArrowTransformConverter : IValueConverter
{
    private static readonly RotateTransform Rotated = new(90);

    static TreeExpandArrowTransformConverter()
    {
        Rotated.Freeze();
    }

    public object? Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true ? Rotated : null;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public class ReportRowFontWeightConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is NodeViewModel node && (node.HasChildren || node.IsPoint))
            return FontWeights.SemiBold;
        return FontWeights.Normal;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public class PointRowForegroundConverter : IValueConverter
{
    private static readonly SolidColorBrush AccentBrush = CreateBrush(0x05, 0x74, 0xAF);

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true ? AccentBrush : DependencyProperty.UnsetValue;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        Binding.DoNothing;

    private static SolidColorBrush CreateBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}

public class AuditBadgeBackgroundConverter : IValueConverter
{
    private static readonly SolidColorBrush DiffBrush = CreateBrush(0xFE, 0xE4, 0xE2);
    private static readonly SolidColorBrush WarnBrush = CreateBrush(0xFE, 0xF0, 0xC7);

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var isActive = value is true;
        if (!isActive) return Brushes.Transparent;
        return string.Equals(parameter as string, "warnings", StringComparison.OrdinalIgnoreCase) ? WarnBrush : DiffBrush;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        Binding.DoNothing;

    private static SolidColorBrush CreateBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}

public class AuditBadgeBorderBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush DiffBorder = CreateBrush(0xFD, 0xA2, 0x9B);
    private static readonly SolidColorBrush WarnBorder = CreateBrush(0xFE, 0xC8, 0x4B);

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var isActive = value is true;
        if (!isActive) return Brushes.LightGray;
        return string.Equals(parameter as string, "warnings", StringComparison.OrdinalIgnoreCase) ? WarnBorder : DiffBorder;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        Binding.DoNothing;

    private static SolidColorBrush CreateBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}

public class AuditBadgeForegroundConverter : IValueConverter
{
    private static readonly SolidColorBrush DiffText = CreateBrush(0xB4, 0x23, 0x18);
    private static readonly SolidColorBrush WarnText = CreateBrush(0xB5, 0x47, 0x08);

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var isActive = value is true;
        if (!isActive) return Brushes.Gray;
        return string.Equals(parameter as string, "warnings", StringComparison.OrdinalIgnoreCase) ? WarnText : DiffText;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        Binding.DoNothing;

    private static SolidColorBrush CreateBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}

public class AuditStatusBackgroundConverter : IValueConverter
{
    private static readonly SolidColorBrush DiffBrush = CreateBrush(0xFE, 0xE4, 0xE2);
    private static readonly SolidColorBrush WarnBrush = CreateBrush(0xFE, 0xF0, 0xC7);

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true ? WarnBrush : DiffBrush;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        Binding.DoNothing;

    private static SolidColorBrush CreateBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}

public class AuditStatusForegroundConverter : IValueConverter
{
    private static readonly SolidColorBrush DiffText = CreateBrush(0xB4, 0x23, 0x18);
    private static readonly SolidColorBrush WarnText = CreateBrush(0xB5, 0x47, 0x08);

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true ? WarnText : DiffText;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        Binding.DoNothing;

    private static SolidColorBrush CreateBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}

