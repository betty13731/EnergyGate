using System.Globalization;
using System.Windows;
using System.Windows.Media;
using EnergyGate.Clients.Common.Assets;

namespace Steampower.Wpf.Converters;

public class ArchiveProtectionConverter : OneWayValueConverter
{
    private static readonly Geometry Locked = ParseGeometry(AppIcons.ArchiveLocked);
    private static readonly Geometry Unlocked = ParseGeometry(AppIcons.ArchiveUnlocked);
    private static readonly Brush LockedBrush = FrozenBrushFactory.FromRgb(0xB4, 0x23, 0x18);
    private static readonly Brush UnlockedBrush = FrozenBrushFactory.FromRgb(0x66, 0x70, 0x85);

    public override object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not bool frozen) return DependencyProperty.UnsetValue;
        return parameter is "Stroke"
            ? frozen ? LockedBrush : UnlockedBrush
            : frozen ? Locked : Unlocked;
    }

    private static Geometry ParseGeometry(string path)
    {
        var geometry = Geometry.Parse(path);
        geometry.Freeze();
        return geometry;
    }
}
