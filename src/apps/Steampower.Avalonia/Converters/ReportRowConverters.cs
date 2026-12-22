using System.Globalization;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using EnergyGate.Clients.Common.Models.Steampower;
using EnergyGate.Clients.Common.ViewModels.Steampower;

namespace Steampower.Avalonia.Converters;

public class ReportRowFontWeightConverter : OneWayValueConverter
{
    public override object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is NodeViewModel { IsReportRowEmphasized: true }
            ? FontWeight.SemiBold
            : FontWeight.Normal;
}

public class PointRowForegroundConverter : OneWayValueConverter
{
    private static readonly IBrush AccentBrush = new SolidColorBrush(Color.FromRgb(0x05, 0x74, 0xAF));

    public override object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true || value is NodeViewModel { IsPoint: true } ? AccentBrush : BindingOperations.DoNothing;
}

public class PointsViewRowFontWeightConverter : OneWayValueConverter
{
    public override object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is NodeViewModel { HasChildren: true }
            ? FontWeight.SemiBold
            : FontWeight.Normal;
}

public class PointsViewFieldFontWeightConverter : OneWayValueConverter
{
    public override object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is NodeViewModel { IsPoint: true }
            ? FontWeight.Bold
            : value is NodeViewModel { HasChildren: true }
                ? FontWeight.SemiBold
                : FontWeight.Normal;
}

public class TemplateNodeIconConverter : OneWayValueConverter, IMultiValueConverter
{
    private static readonly Lazy<Bitmap> Folder = Load("folder.png");
    private static readonly Lazy<Bitmap> OpenFolder = Load("folder_open.png");
    private static readonly Lazy<Bitmap> Add = Load("add.png");
    private static readonly Lazy<Bitmap> Delete = Load("delete.png");
    private static readonly Lazy<Bitmap> Information = Load("info.png");

    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        if (string.Equals(parameter as string, "Folder", StringComparison.Ordinal))
        {
            var hasChildren = values.Count > 0 && values[0] is true;
            return hasChildren
                ? GetNodeIcon(string.Empty, values.Count > 1 && values[1] is true)
                : null;
        }

        var sign = values.Count > 0 ? values[0] as string ?? string.Empty : string.Empty;
        var isExpanded = values.Count > 1 && values[1] is true;

        return GetNodeIcon(sign, isExpanded);
    }

    public override object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string sign ? GetSignIcon(sign) : null;

    public static Bitmap? GetSignIcon(string sign) =>
        TemplateNodeIconResolver.ResolveSignIcon(sign) is { } icon ? GetIcon(icon) : null;

    public static Bitmap GetNodeIcon(string sign, bool isExpanded) =>
        GetIcon(TemplateNodeIconResolver.ResolveNodeIcon(sign, isExpanded));

    private static Bitmap GetIcon(TemplateNodeIconKind icon) => icon switch
    {
        TemplateNodeIconKind.OpenFolder => OpenFolder.Value,
        TemplateNodeIconKind.Add => Add.Value,
        TemplateNodeIconKind.Delete => Delete.Value,
        TemplateNodeIconKind.Information => Information.Value,
        _ => Folder.Value
    };

    private static Lazy<Bitmap> Load(string asset) => new(() =>
        new Bitmap(AssetLoader.Open(new Uri($"avares://Steampower.Avalonia/Assets/{asset}"))));
}

public class TemplateNodeSignVisibilityConverter : OneWayValueConverter
{
    public override object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string sign && TemplateNodeIconResolver.ResolveSignIcon(sign).HasValue;
}
