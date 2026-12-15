using System.Data.Common;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Services;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class SteampowerInputServiceTests
{
    [TestMethod]
    public async Task SaveInputAsync_PowerUsesUpdatePowerCommand()
    {
        await AssertInputCommandAsync(DataType.Power, DbCommandType.UpdatePower);
    }

    [TestMethod]
    public async Task SaveInputAsync_EnergyUsesUpdateEnergyCommand()
    {
        await AssertInputCommandAsync(DataType.Energy, DbCommandType.UpdateEnergy);
    }

    [TestMethod]
    public async Task SaveInputAsync_UnsupportedDataTypeDoesNotWrite()
    {
        var pointData = new RecordingPointDataService();
        var service = new SteampowerInputService(pointData);

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.SaveInputAsync(12, new DateTime(2026, 12, 4), 73.25, DataType.None));

        Assert.IsNull(pointData.Command);
    }

    private static async Task AssertInputCommandAsync(DataType data, DbCommandType expectedCommand)
    {
        var pointData = new RecordingPointDataService();
        var service = new SteampowerInputService(pointData);
        var date = new DateTime(2026, 12, 4, 10, 30, 0);
        using var cancellation = new CancellationTokenSource();

        await service.SaveInputAsync(12, date, 73.25, data, cancellation.Token);

        Assert.AreEqual(expectedCommand, pointData.Command!.CommandType);
        Assert.AreEqual(cancellation.Token, pointData.CancellationToken);
        var parameters = pointData.Command.Parameters!.Cast<DbParameter>()
            .ToDictionary(parameter => parameter.ParameterName, parameter => parameter.Value);
        Assert.AreEqual(12, Convert.ToInt32(parameters["@id"]));
        Assert.AreEqual(date, parameters["@date"]);
        Assert.AreEqual(73.25, Convert.ToDouble(parameters["@data0"]));
    }

    private sealed class RecordingPointDataService : IPointDataService
    {
        public IDbCommandContext? Command { get; private set; }
        public CancellationToken CancellationToken { get; private set; }

        public Task<IEnumerable<(int id, DateTime date)>> GetLastPowerDates(CancellationToken Cancel = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<PowerReadingDto>> GetPowerReadingsAsync(
            IReadOnlyCollection<int> accPointIds,
            DateTime fromInclusive,
            DateTime toExclusive,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<EnergyReadingDto>> GetEnergyReadingsAsync(
            IReadOnlyCollection<int> accPointIds,
            DateTime fromInclusive,
            DateTime toExclusive,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<EnergyReadingDto>> GetLatestEnergyReadingsBeforeAsync(
            IReadOnlyCollection<int> accPointIds,
            DateTime beforeExclusive,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<EnergyReadingDto>> GetLatestEnergyReadingsInRangeAsync(
            IReadOnlyCollection<int> accPointIds,
            DateTime fromInclusive,
            DateTime toInclusive,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<SteampowerCalculationRunReadings> LoadCalculationRunReadingsAsync(
            IReadOnlyCollection<int> powerPointIds,
            IReadOnlyCollection<int> energyPointIds,
            IReadOnlyCollection<int> dailyPointIds,
            ReportPeriod period,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<int> ExecuteBatchCommand(IEnumerable<IDbCommandContext> pointDatas, CancellationToken Cancel = default)
        {
            Command = pointDatas.Single();
            CancellationToken = Cancel;
            return Task.FromResult(1);
        }
    }
}
