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

