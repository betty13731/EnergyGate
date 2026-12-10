using System.Globalization;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using EnergyGate.Clients.Common.ViewModels.Steampower;

namespace Steampower.Avalonia.Converters;

public class ReportRowFontWeightConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is NodeViewModel { HasChildren: true } or NodeViewModel { IsPoint: true }
            ? FontWeight.SemiBold
            : FontWeight.Normal;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        BindingOperations.DoNothing;
}

public class PointRowForegroundConverter : IValueConverter
{
    private static readonly IBrush AccentBrush = new SolidColorBrush(Color.FromRgb(0x05, 0x74, 0xAF));

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true || value is NodeViewModel { IsPoint: true } ? AccentBrush : BindingOperations.DoNothing;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        BindingOperations.DoNothing;
}

public class PointsViewRowFontWeightConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is NodeViewModel { HasChildren: true }
            ? FontWeight.SemiBold
            : FontWeight.Normal;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        BindingOperations.DoNothing;
}

public class PointsViewFieldFontWeightConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is NodeViewModel { IsPoint: true }
            ? FontWeight.Bold
            : value is NodeViewModel { HasChildren: true }
                ? FontWeight.SemiBold
                : FontWeight.Normal;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        BindingOperations.DoNothing;
}

public class TemplateNodeIconConverter : IMultiValueConverter, IValueConverter
{
    private static readonly Lazy<Bitmap> Folder = Load("folder.ico");
    private static readonly Lazy<Bitmap> OpenFolder = Load("folder_open.ico");
    private static readonly Lazy<Bitmap> Add = Load("add.png");
    private static readonly Lazy<Bitmap> Delete = Load("delete.png");
    private static readonly Lazy<Bitmap> Information = Load("info.png");

    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        var sign = values.Count > 0 ? values[0] as string ?? string.Empty : string.Empty;
        var isExpanded = values.Count > 1 && values[1] is true;

        return GetNodeIcon(sign, isExpanded);
    }

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string sign ? GetSignIcon(sign) : null;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        BindingOperations.DoNothing;

    public static Bitmap? GetSignIcon(string sign) => sign switch
    {
        "+" => Add.Value,
        "-" => Delete.Value,
        "__" => Information.Value,
        _ => null
    };

    public static Bitmap GetNodeIcon(string sign, bool isExpanded) => sign switch
    {
        "+" => Add.Value,
        "-" => Delete.Value,
        "__" => Information.Value,
        "" when isExpanded => OpenFolder.Value,
        _ => Folder.Value
    };

    private static Lazy<Bitmap> Load(string asset) => new(() =>
        new Bitmap(AssetLoader.Open(new Uri($"avares://Steampower.Avalonia/Assets/{asset}"))));
}
