using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Services;
using EnergyGate.Core.DataAccess.Context;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class ArchiveDataServiceTests
{
    [TestMethod]
    public async Task SaveArchiveSnapshotAsync_PersistsHeaderAndTreeRows()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var factory = CreateFactory(connection);
        await CreateSchemaAsync(factory);
        var service = new ArchiveDataService(factory, NullLogger<ArchiveDataService>.Instance);
        var date = new DateTime(2026, 12, 4, 10, 11, 12);

        await service.SaveArchiveSnapshotAsync(ArchivePeriod.Monthly, date,
        [
            new() { Level = 0, Id = 1, Name = "Root", Type = ObjectType.Group, DocId = DocumentType.BalanceTotal },
            new() { Level = 1, Id = 2, Parent = 1, Name = "Point", Type = ObjectType.Point, DocId = DocumentType.Points, Ap = 42.5 }
        ]);

        Assert.IsTrue(await service.ArchiveExistsAsync(ArchivePeriod.Monthly, date));
        var rows = await service.GetArchivedTreeAsync(ArchivePeriod.Monthly, date);
        Assert.AreEqual(2, rows.Count);
        Assert.AreEqual(1, rows.Single(item => item.Id == 2).Parent);
        Assert.AreEqual(42.5, rows.Single(item => item.Id == 2).Ap);
    }

    [TestMethod]
    public async Task SaveArchiveSnapshotAsync_RollsBackHeaderAndEarlierRowsWhenLaterInsertFails()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var factory = CreateFactory(connection);
        await CreateSchemaAsync(factory);
        var service = new ArchiveDataService(factory, NullLogger<ArchiveDataService>.Instance);
        var date = new DateTime(2026, 12, 4);

        await Assert.ThrowsExactlyAsync<DbUpdateException>(() => service.SaveArchiveSnapshotAsync(
            ArchivePeriod.Monthly,
            date,
            [
                new() { Level = 0, Id = 1, Name = "Root", Type = ObjectType.Group, DocId = DocumentType.BalanceTotal },
                new() { Level = 1, Id = 2, Parent = 999, Name = "Orphan", Type = ObjectType.Point, DocId = DocumentType.Points }
            ]));

        await using var verificationContext = await factory.CreateDbContextAsync();
        Assert.AreEqual(0, await verificationContext.Archs.CountAsync());
        Assert.AreEqual(0, await verificationContext.ArchTreeSchema.CountAsync());
    }

    private static TestContextFactory CreateFactory(SqliteConnection connection)
    {
        var options = new DbContextOptionsBuilder<ArchivesContext>()
            .UseSqlite(connection)
            .Options;
        return new TestContextFactory(options);
    }

    private static async Task CreateSchemaAsync(TestContextFactory factory)
    {
        await using var context = await factory.CreateDbContextAsync();
        await context.Database.EnsureCreatedAsync();
    }

    private sealed class TestContextFactory(DbContextOptions<ArchivesContext> options) : IDbContextFactory<ArchivesContext>
    {
        public ArchivesContext CreateDbContext() => new(options);

        public Task<ArchivesContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(CreateDbContext());
    }
}
