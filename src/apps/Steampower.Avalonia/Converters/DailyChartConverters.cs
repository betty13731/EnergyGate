using System.Globalization;
using Avalonia.Data;
using Avalonia.Data.Converters;
using EnergyGate.Clients.Common.ViewModels.Steampower;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;

namespace Steampower.Avalonia.Converters;

public class DailyChartSeriesConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not DailyChartData data) return Array.Empty<ISeries>();
        return new ISeries[]
        {
            new LineSeries<double?> { Name = "Архив", Values = data.Points.Select(point => point.ArchiveProfile).ToArray(), GeometrySize = 7 },
            new LineSeries<double?> { Name = "Счётчик", Values = data.Points.Select(point => point.MeterConsumption).ToArray(), GeometrySize = 7 },
            new LineSeries<double?> { Name = "Расчёт", Values = data.Points.Select(point => point.CalculatedConsumption).ToArray(), GeometrySize = 7 }
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        BindingOperations.DoNothing;
}

public class DailyChartAxesConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not DailyChartData data) return Array.Empty<Axis>();
        return new[] { new Axis { Labels = data.Points.Select(point => point.Date.ToString("dd.MM", culture)).ToArray() } };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        BindingOperations.DoNothing;
}

public class DailyChartYAxesConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        new[] { new Axis { Name = "кВт·ч" } };

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        BindingOperations.DoNothing;
}