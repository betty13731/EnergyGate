using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using EnergyGate.Clients.Common.ViewModels.Steampower;

namespace Steampower.Wpf.Converters;

internal static class AuditBrushPalette
{
    internal static readonly SolidColorBrush DiffBackground = FrozenBrushFactory.FromRgb(0xFE, 0xE4, 0xE2);
    internal static readonly SolidColorBrush WarnBackground = FrozenBrushFactory.FromRgb(0xFE, 0xF0, 0xC7);
    internal static readonly SolidColorBrush DiffBorder = FrozenBrushFactory.FromRgb(0xFD, 0xA2, 0x9B);
    internal static readonly SolidColorBrush WarnBorder = FrozenBrushFactory.FromRgb(0xFE, 0xC8, 0x4B);
    internal static readonly SolidColorBrush DiffText = FrozenBrushFactory.FromRgb(0xB4, 0x23, 0x18);
    internal static readonly SolidColorBrush WarnText = FrozenBrushFactory.FromRgb(0xB5, 0x47, 0x08);
}

public class InverseBooleanConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is bool b ? !b : false;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is bool b ? !b : false;
}

public class TreeExpandArrowTransformConverter : OneWayValueConverter
{
    private static readonly RotateTransform Rotated = new(90);

    static TreeExpandArrowTransformConverter()
    {
        Rotated.Freeze();
    }

    public override object? Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true ? Rotated : null;
}

public class ReportRowFontWeightConverter : OneWayValueConverter
{
    public override object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is NodeViewModel { IsReportRowEmphasized: true }
            ? FontWeights.SemiBold
            : FontWeights.Normal;
}

public class PointRowForegroundConverter : OneWayValueConverter
{
    private static readonly SolidColorBrush AccentBrush = FrozenBrushFactory.FromRgb(0x05, 0x74, 0xAF);

    public override object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true ? AccentBrush : DependencyProperty.UnsetValue;
}

public class AuditBadgeBackgroundConverter : OneWayValueConverter
{
    public override object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var isActive = value is true;
        if (!isActive) return Brushes.Transparent;
        return string.Equals(parameter as string, "warnings", StringComparison.OrdinalIgnoreCase)
            ? AuditBrushPalette.WarnBackground
            : AuditBrushPalette.DiffBackground;
    }
}

public class AuditBadgeBorderBrushConverter : OneWayValueConverter
{
    public override object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var isActive = value is true;
        if (!isActive) return Brushes.LightGray;
        return string.Equals(parameter as string, "warnings", StringComparison.OrdinalIgnoreCase)
            ? AuditBrushPalette.WarnBorder
            : AuditBrushPalette.DiffBorder;
    }
}

public class AuditBadgeForegroundConverter : OneWayValueConverter
{
    public override object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var isActive = value is true;
        if (!isActive) return Brushes.Gray;
        return string.Equals(parameter as string, "warnings", StringComparison.OrdinalIgnoreCase)
            ? AuditBrushPalette.WarnText
            : AuditBrushPalette.DiffText;
    }
}

public class AuditStatusBackgroundConverter : OneWayValueConverter
{
    public override object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true ? AuditBrushPalette.WarnBackground : AuditBrushPalette.DiffBackground;
}

public class AuditStatusForegroundConverter : OneWayValueConverter
{
    public override object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true ? AuditBrushPalette.WarnText : AuditBrushPalette.DiffText;
}

