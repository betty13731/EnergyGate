using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Services;
using EnergyGate.Core.DataAccess.Context;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class PointDataServiceTests
{
    [TestMethod]
    public async Task ExecuteBatchCommand_PersistsEnergyAndPowerReadings()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<PointDataContext>()
            .UseSqlite(connection)
            .Options;
        var factory = new TestContextFactory<PointDataContext>(options, value => new PointDataContext(value));
        await using (var context = await factory.CreateDbContextAsync())
            await context.Database.EnsureCreatedAsync();

        var service = new PointDataService(factory, NullLogger<PointDataService>.Instance);
        var date = new DateTime(2026, 12, 4, 10, 0, 0);
        IDbCommandContext[] commands =
        [
            new DbCommandContext(DbCommandType.InsertEnergy, new Dictionary<string, object>
            {
                ["@id"] = 1,
                ["@date"] = date,
                ["@data0"] = 12.5,
                ["@data1"] = 1.5,
                ["@data2"] = 2.5,
                ["@data3"] = 0.5
            }),
            new DbCommandContext(DbCommandType.InsertPower, new Dictionary<string, object>
            {
                ["@id"] = 2,
                ["@date"] = date,
                ["@data0"] = 22.5,
                ["@data1"] = 3.5,
                ["@data2"] = 4.5,
                ["@data3"] = 1.5,
                ["@pi"] = 30,
                ["@bad"] = false
            })
        ];

        var affected = await service.ExecuteBatchCommand(commands);

        Assert.AreEqual(2, affected);
        await using var verificationContext = await factory.CreateDbContextAsync();
        var energy = await verificationContext.Energies.SingleAsync();
        var power = await verificationContext.Powers.SingleAsync();
        Assert.AreEqual(1, energy.AccPointId);
        Assert.AreEqual(12.5, energy.Ap);
        Assert.AreEqual(date, energy.PollDate);
        Assert.AreEqual(2, power.AccPointId);
        Assert.AreEqual(22.5, power.Ap);
        Assert.AreEqual(30, power.Tintegr);
        Assert.IsFalse(power.IsBad);
    }

    private sealed class TestContextFactory<TContext>(
        DbContextOptions<TContext> options,
        Func<DbContextOptions<TContext>, TContext> createContext) : IDbContextFactory<TContext>
        where TContext : DbContext
    {
        public TContext CreateDbContext() => createContext(options);

        public Task<TContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(CreateDbContext());
    }
}
