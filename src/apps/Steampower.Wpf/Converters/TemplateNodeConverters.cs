using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using EnergyGate.Clients.Common.Models.Steampower;

namespace Steampower.Wpf.Converters;

public class TemplateNodeIconConverter : IMultiValueConverter, IValueConverter
{
    private static readonly ImageSource Folder = Load("folder.ico");
    private static readonly ImageSource OpenFolder = Load("folder_open.ico");
    private static readonly ImageSource Add = Load("add.png");
    private static readonly ImageSource Delete = Load("delete.png");
    private static readonly ImageSource Information = Load("info.png");

    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length < 3 || values[0] is not string sign)
            return DependencyProperty.UnsetValue;

        return GetImageSource(sign, values[2] is true);
    }

    public static ImageSource GetImageSource(string sign, bool isExpanded) =>
        GetImageSource(TemplateNodeIconResolver.ResolveNodeIcon(sign, isExpanded));

    public object? Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is string sign && TemplateNodeIconResolver.ResolveSignIcon(sign) is { } icon
            ? GetImageSource(icon)
            : null;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();

    private static ImageSource GetImageSource(TemplateNodeIconKind icon) => icon switch
    {
        TemplateNodeIconKind.OpenFolder => OpenFolder,
        TemplateNodeIconKind.Add => Add,
        TemplateNodeIconKind.Delete => Delete,
        TemplateNodeIconKind.Information => Information,
        _ => Folder
    };

    private static ImageSource Load(string asset) => new BitmapImage(
        new Uri($"pack://application:,,,/Steampower.Wpf;component/Assets/{asset}", UriKind.Absolute));
}

public class InverseBooleanToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is bool isDocumentRoot && isDocumentRoot ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public class BooleanToHiddenVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true ? Visibility.Visible : Visibility.Hidden;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public class TreeLevelIndentConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        new Thickness((value is int level ? level : 0) * 18, 0, 0, 0);

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
