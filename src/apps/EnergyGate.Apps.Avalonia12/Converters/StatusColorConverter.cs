using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using EnergyGate.Common.Enums;

namespace EnergyGate.Apps.Avalonia12.Client.Converters;

public sealed class StatusColorConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is Status status
            ? status switch
            {
                Status.IsRunning => Brushes.Green,
                Status.Success or Status.Found => Brushes.DodgerBlue,
                Status.NotFound => Brushes.OrangeRed,
                Status.Failed => Brushes.Red,
                Status.Stopped => Brushes.Orange,
                Status.IsPolling => Brushes.LightGreen,
                _ => Brushes.LightGray
            }
            : Brushes.LightGray;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
