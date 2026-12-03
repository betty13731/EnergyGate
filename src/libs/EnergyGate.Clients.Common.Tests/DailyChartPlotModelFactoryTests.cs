using EnergyGate.Clients.Common.Services.Steampower;
using EnergyGate.Clients.Common.ViewModels.Steampower;
using OxyPlot.Axes;
using OxyPlot.Series;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class DailyChartPlotModelFactoryTests
{
    [TestMethod]
    public void Create_MapsDailyMeasurementsIntoThreeSeriesAndPreservesMissingValues()
    {
        var firstDate = new DateTime(2026, 1, 1);
        var secondDate = firstDate.AddDays(1);
        var data = new DailyChartData("Точка",
        [
            new DailyChartPoint(firstDate, 1.5, 2.5, 3.5),
            new DailyChartPoint(secondDate, null, 4.5, null)
        ]);

        var model = DailyChartPlotModelFactory.Create(data);

        Assert.AreEqual(2, model.Axes.Count);
        Assert.AreEqual(3, model.Series.Count);

        var archive = (LineSeries)model.Series[0];
        Assert.AreEqual("Архив", archive.Title);
        Assert.AreEqual(2, archive.Points.Count);
        Assert.AreEqual(DateTimeAxis.ToDouble(firstDate), archive.Points[0].X);
        Assert.AreEqual(1.5, archive.Points[0].Y);
        Assert.IsTrue(double.IsNaN(archive.Points[1].Y));

        var meter = (LineSeries)model.Series[1];
        Assert.AreEqual("Счётчик", meter.Title);
        Assert.AreEqual(4.5, meter.Points[1].Y);

        var calculated = (LineSeries)model.Series[2];
        Assert.AreEqual("Расчёт", calculated.Title);
        Assert.IsTrue(double.IsNaN(calculated.Points[1].Y));
    }
}
