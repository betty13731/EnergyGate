using System.Globalization;
using Avalonia.Data;
using Avalonia.Data.Converters;
using EnergyGate.Clients.Common.ViewModels.Steampower;
using OxyPlot;
using OxyPlot.Axes;
using OxyPlot.Legends;
using OxyPlot.Series;

namespace Steampower.Avalonia.Converters;

public class DailyChartOxyPlotModelConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not DailyChartData data)
            return null;

        var textColor = OxyColor.FromRgb(70, 70, 70);
        var axisColor = OxyColor.FromRgb(208, 213, 221);
        var gridColor = OxyColor.FromRgb(235, 235, 235);
        var model = new PlotModel
        {
            Background = OxyColors.White,
            PlotAreaBackground = OxyColors.White,
            PlotAreaBorderColor = gridColor,
            TextColor = textColor,
            DefaultFont = "Arial",
            DefaultFontSize = 14,
            DefaultColors =
            [
                OxyColor.FromRgb(33, 150, 243),
                OxyColor.FromRgb(244, 67, 54),
                OxyColor.FromRgb(139, 195, 74)
            ]
        };
        model.Legends.Add(new Legend
        {
            LegendPlacement = LegendPlacement.Outside,
            LegendPosition = LegendPosition.TopCenter,
            LegendOrientation = LegendOrientation.Horizontal,
            LegendFont = "Arial",
            LegendFontSize = 13,
            LegendTextColor = OxyColor.FromRgb(30, 30, 30),
            LegendBackground = OxyColors.Transparent,
            LegendBorder = OxyColors.Transparent,
            LegendPadding = 0,
            LegendItemSpacing = 12
        });
        model.Axes.Add(new DateTimeAxis
        {
            Position = AxisPosition.Bottom,
            StringFormat = "dd.MM",
            MajorGridlineStyle = LineStyle.None,
            AxislineColor = axisColor,
            AxislineThickness = 1,
            TicklineColor = axisColor,
            MajorTickSize = 0,
            Font = "Arial",
            FontSize = 13,
            TextColor = textColor
        });
        model.Axes.Add(new LinearAxis
        {
            Position = AxisPosition.Left,
            Title = "кВт·ч",
            MajorGridlineStyle = LineStyle.Solid,
            MajorGridlineColor = gridColor,
            MajorGridlineThickness = 1,
            AxislineColor = axisColor,
            AxislineThickness = 1,
            TicklineColor = axisColor,
            MajorTickSize = 0,
            Font = "Arial",
            FontSize = 13,
            TextColor = textColor,
            TitleFont = "Arial",
            TitleFontSize = 14,
            TitleColor = textColor
        });
        model.Series.Add(CreateSeries("Архив", data.Points, point => point.ArchiveProfile));
        model.Series.Add(CreateSeries("Счётчик", data.Points, point => point.MeterConsumption));
        model.Series.Add(CreateSeries("Расчёт", data.Points, point => point.CalculatedConsumption));
        return model;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        BindingOperations.DoNothing;

    private static LineSeries CreateSeries(
        string title,
        IReadOnlyList<DailyChartPoint> points,
        Func<DailyChartPoint, double?> selectValue)
    {
        var series = new LineSeries
        {
            Title = title,
            MarkerType = MarkerType.Circle,
            MarkerSize = 3.5,
            MarkerFill = OxyColors.White,
            MarkerStroke = OxyColors.Automatic,
            MarkerStrokeThickness = 2,
            StrokeThickness = 3
        };
        foreach (var point in points)
            series.Points.Add(new DataPoint(DateTimeAxis.ToDouble(point.Date), selectValue(point) ?? double.NaN));
        return series;
    }
}
