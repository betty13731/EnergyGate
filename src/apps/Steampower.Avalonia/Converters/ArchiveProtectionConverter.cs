using System.Globalization;
using Avalonia;
using Avalonia.Media;
using EnergyGate.Clients.Common.Assets;

namespace Steampower.Avalonia.Converters;

public class ArchiveProtectionConverter : OneWayValueConverter
{
    private static readonly Geometry Locked = StreamGeometry.Parse(AppIcons.ArchiveLocked);
    private static readonly Geometry Unlocked = StreamGeometry.Parse(AppIcons.ArchiveUnlocked);
    private static readonly IBrush LockedBrush = new SolidColorBrush(Color.FromRgb(0xB4, 0x23, 0x18));
    private static readonly IBrush UnlockedBrush = new SolidColorBrush(Color.FromRgb(0x66, 0x70, 0x85));

    public override object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not bool frozen) return AvaloniaProperty.UnsetValue;
        return parameter is "Stroke"
            ? frozen ? LockedBrush : UnlockedBrush
            : frozen ? Locked : Unlocked;
    }
}
