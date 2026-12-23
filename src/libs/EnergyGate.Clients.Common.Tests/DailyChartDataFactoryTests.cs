using EnergyGate.Clients.Common.Services.Steampower;
using EnergyGate.Clients.Common.ViewModels.Steampower;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class DailyChartDataFactoryTests
{
    [TestMethod]
    public void Create_FillsMissingDatesBetweenMeasurements()
    {
        var startDate = new DateTime(2026, 1, 1);
        var endDate = startDate.AddDays(2);
        var rows = new[]
        {
            CreateRow(startDate, archiveProfile: 1.5),
            CreateRow(endDate, meterConsumption: 3.5)
        };

        var data = DailyChartDataFactory.Create("Точка", startDate, endDate, rows);

        Assert.IsNotNull(data);
        Assert.AreEqual("Точка", data.Title);
        Assert.AreEqual(3, data.Points.Count);
        Assert.AreEqual(startDate, data.Points[0].Date);
        Assert.AreEqual(1.5, data.Points[0].ArchiveProfile);
        Assert.AreEqual(startDate.AddDays(1), data.Points[1].Date);
        Assert.IsNull(data.Points[1].ArchiveProfile);
        Assert.AreEqual(endDate, data.Points[2].Date);
        Assert.AreEqual(3.5, data.Points[2].MeterConsumption);
    }

    [TestMethod]
    public void Create_ReturnsNullWhenAllDailyMeasurementsAreMissing()
    {
        var date = new DateTime(2026, 1, 1);
        var rows = new[] { CreateRow(date) };

        var data = DailyChartDataFactory.Create("Точка", date, date, rows);

        Assert.IsNull(data);
    }

    private static DailyMeasurementViewModel CreateRow(
        DateTime date,
        double? archiveProfile = null,
        double? meterConsumption = null) =>
        new(new DailyMeasurementDto
        {
            Date = date,
            Data = archiveProfile.HasValue ? DataType.Power : meterConsumption.HasValue ? DataType.Energy : DataType.None,
            PowerValue = archiveProfile,
            StartValue = meterConsumption.HasValue ? 0 : null,
            EndValue = meterConsumption
        });
}
