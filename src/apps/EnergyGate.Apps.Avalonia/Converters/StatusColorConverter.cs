using Avalonia.Data;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Avalonia.Data.Converters;
using EnergyGate.Common.Enums;
using Avalonia.Media;
namespace EnergyGate.Apps.Avalonia.Client.Converters;

/// <summary>Преобразует состояние опроса устройства в цвет кисти Avalonia.</summary>
public class StatusColorConverter : IValueConverter
{
    public static readonly StatusColorConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter,
                                                            CultureInfo culture)
    {
        if (value is Status
            && targetType.IsAssignableTo(typeof(IBrush)))
        {
            switch (value)
            {
                case Status.IsRunning: return Brushes.Green;
                case Status.Success: return Brushes.DodgerBlue;
                case Status.NotFound: return Brushes.OrangeRed;
                case Status.Failed: return Brushes.Red;
                case Status.Found: return Brushes.DodgerBlue;
                case Status.Stopped: return Brushes.Orange;
                case Status.IsPolling: return Brushes.LightGreen;
                default:
                    return Brushes.LightGray;
            }
        }
        // converter used for the wrong type
        return new BindingNotification(new InvalidCastException(),
                                                BindingErrorType.Error);
    }

    public object ConvertBack(object? value, Type targetType,
                                object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
