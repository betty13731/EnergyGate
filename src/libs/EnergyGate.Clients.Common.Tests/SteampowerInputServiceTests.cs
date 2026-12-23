using System.Data.Common;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Services;
using EnergyGate.Core.BusinessLogic.Steampower;
using EnergyGate.Core.DataAccess.Context;
using EnergyGate.Core.Domen.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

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
    [DataRow(0, 1d)]
    [DataRow(-1, 0d)]
    [DataRow(12, double.NaN)]
    [DataRow(12, double.PositiveInfinity)]
    public async Task SaveInputAsync_InvalidReadingDoesNotWrite(int id, double value)
    {
        var points = new RecordingPointDataService();
        var (connection, factory) = await CreateDeviceFactoryAsync();
        await using var connectionLifetime = connection;
        var service = new SteampowerInputService(points, factory);

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.SaveInputAsync(id, new DateTime(2026, 12, 11), value, DataType.Power));

        Assert.IsNull(points.Command);
    }

    [TestMethod]
    public async Task SaveInputAsync_UnsupportedDataTypeDoesNotWrite()
    {
        var pointData = new RecordingPointDataService();
        var (connection, factory) = await CreateDeviceFactoryAsync();
        await using var connectionLifetime = connection;
        var service = new SteampowerInputService(pointData, factory);

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.SaveInputAsync(12, new DateTime(2026, 12, 4), 73.25, DataType.None));

        Assert.IsNull(pointData.Command);
    }

    [TestMethod]
    public async Task SaveInputAsync_RejectsAutomaticPointsAndMismatchedTypes()
    {
        var points = new RecordingPointDataService();
        var (connection, factory) = await CreateDeviceFactoryAsync(
            new AccPoint { Id = 12, Name = "Автоматическая", Data = DataType.Power, Auto = true },
            new AccPoint { Id = 13, Name = "Мощность", Data = DataType.Power, Auto = false });
        await using var connectionLifetime = connection;
        var service = new SteampowerInputService(points, factory);

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.SaveInputAsync(12, new DateTime(2026, 12, 11), 1, DataType.Power));
        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.SaveInputAsync(13, new DateTime(2026, 12, 10, 23, 56, 0), 1, DataType.Energy));

        Assert.IsNull(points.Command);
    }

    private static async Task AssertInputCommandAsync(DataType data, DbCommandType expectedCommand)
    {
        var pointData = new RecordingPointDataService();
        var (connection, factory) = await CreateDeviceFactoryAsync(
            new AccPoint { Id = 12, Name = "Точка", Data = data, Auto = false });
        await using var connectionLifetime = connection;
        var service = new SteampowerInputService(pointData, factory);
        var date = data == DataType.Power
            ? new DateTime(2026, 12, 11)
            : new DateTime(2026, 12, 10, 23, 56, 0);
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

    private static async Task<(SqliteConnection Connection, PooledDbContextFactory<DevicesContext> Factory)> CreateDeviceFactoryAsync(
        params AccPoint[] points)
    {
        var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=False");
        await connection.OpenAsync();
        var factory = new PooledDbContextFactory<DevicesContext>(
            new DbContextOptionsBuilder<DevicesContext>().UseSqlite(connection).Options);
        await using var context = await factory.CreateDbContextAsync();
        await context.Database.EnsureCreatedAsync();
        if (points.Length > 0)
        {
            context.AccPoints.AddRange(points);
            await context.SaveChangesAsync();
        }
        return (connection, factory);
    }

    internal sealed class RecordingPointDataService : IPointDataService
    {
        public IDbCommandContext? Command { get; private set; }
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<int> Completion { get; set; } = Task.FromResult(1);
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

        public Task<CalculationReadings> LoadCalculationRunReadingsAsync(
            IReadOnlyCollection<int> powerPointIds,
            IReadOnlyCollection<int> energyPointIds,
            IReadOnlyCollection<int> dailyPointIds,
            ReportPeriod period,
            CancellationToken cancellationToken = default, bool refresh = false) => throw new NotSupportedException();

        public Task<int> ExecuteBatchCommand(IEnumerable<IDbCommandContext> pointDatas, CancellationToken Cancel = default)
        {
            Command = pointDatas.Single();
            CancellationToken = Cancel;
            Started.TrySetResult();
            return Completion;
        }
    }
}
