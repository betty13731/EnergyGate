using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Services;
using EnergyGate.Core.DataAccess.Context;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using System.Data.Common;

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

        var dateF = await service.SaveArchiveSnapshotAsync(ArchivePeriod.Monthly, date,
        [
            new() { Level = 0, Id = 1, Name = "Root", Type = ObjectType.Group, DocId = DocumentType.BalanceTotal },
            new() { Level = 1, Id = 2, Parent = 1, Name = "Point", Type = ObjectType.Point, DocId = DocumentType.Points, Ap = 42.5 }
        ]);

        Assert.IsTrue(await service.ArchiveExistsAsync(ArchivePeriod.Monthly, date));
        Assert.AreEqual((false, (DateTime?)dateF), (await service.GetArchiveHeaderAsync(ArchivePeriod.Monthly, date, default))!.Value);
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

    [TestMethod]
    public async Task SaveArchiveSnapshotAsync_ReplacesTreeForOnlyTheSelectedPeriodAndReturnsStoredDate()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var factory = CreateFactory(connection);
        await CreateSchemaAsync(factory);
        var service = new ArchiveDataService(factory, NullLogger<ArchiveDataService>.Instance);
        var date = new DateTime(2026, 11, 30);

        await service.SaveArchiveSnapshotAsync(ArchivePeriod.Monthly, date,
        [
            new() { Level = 0, Id = 1, Name = "Old root", Type = ObjectType.Group, DocId = DocumentType.BalanceTotal },
            new() { Level = 1, Id = 2, Parent = 1, Name = "Old point", Type = ObjectType.Point, DocId = DocumentType.Points }
        ]);
        var otherDateF = await service.SaveArchiveSnapshotAsync(ArchivePeriod.FirstDecade, date,
        [
            new() { Level = 0, Id = 1, Name = "Other period", Type = ObjectType.Group, DocId = DocumentType.BalanceTotal }
        ]);
        var storedDateF = new DateTime(2026, 12, 5, 13, 0, 0);
        await using var context = await factory.CreateDbContextAsync();
        await context.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER set_archive_date AFTER UPDATE OF datetimestamp_f ON archs
            BEGIN
                UPDATE archs SET datetimestamp_f = '2026-12-05 13:00:00'
                WHERE choice = NEW.choice AND datetimestamp = NEW.datetimestamp;
            END
            """);

        var dateF = await service.SaveArchiveSnapshotAsync(ArchivePeriod.Monthly, date,
        [
            new() { Level = 0, Id = 1, Name = "New root", Type = ObjectType.Group, DocId = DocumentType.BalanceTotal },
            new() { Level = 1, Id = 3, Parent = 1, Name = "New point", Type = ObjectType.Point, DocId = DocumentType.Points, Ap = 5 }
        ]);

        Assert.AreEqual(storedDateF, dateF);
        Assert.AreEqual(2, await context.Archs.CountAsync());
        Assert.AreEqual((false, (DateTime?)dateF), (await service.GetArchiveHeaderAsync(ArchivePeriod.Monthly, date, default))!.Value);
        Assert.AreEqual((false, (DateTime?)otherDateF), (await service.GetArchiveHeaderAsync(ArchivePeriod.FirstDecade, date, default))!.Value);
        var rows = await service.GetArchivedTreeAsync(ArchivePeriod.Monthly, date);
        CollectionAssert.AreEqual(new[] { 1, 3 }, rows.Select(row => row.Id).ToArray());
        Assert.AreEqual(1, rows[1].Parent);
        Assert.AreEqual(5d, rows[1].Ap);
        Assert.AreEqual("Other period", (await service.GetArchivedTreeAsync(ArchivePeriod.FirstDecade, date)).Single().Name);
    }

    [TestMethod]
    public async Task SaveArchiveSnapshotAsync_KeepsExistingRowsAndDateWhenReplacementFails()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var factory = CreateFactory(connection);
        await CreateSchemaAsync(factory);
        var service = new ArchiveDataService(factory, NullLogger<ArchiveDataService>.Instance);
        var date = new DateTime(2026, 11, 30);
        var dateF = await service.SaveArchiveSnapshotAsync(ArchivePeriod.Monthly, date,
        [
            new() { Level = 0, Id = 1, Name = "Old root", Type = ObjectType.Group, DocId = DocumentType.BalanceTotal },
            new() { Level = 1, Id = 2, Parent = 1, Name = "Old point", Type = ObjectType.Point, DocId = DocumentType.Points, Ap = 42.5 }
        ]);

        await Assert.ThrowsExactlyAsync<DbUpdateException>(() => service.SaveArchiveSnapshotAsync(ArchivePeriod.Monthly, date,
        [
            new() { Level = 0, Id = 1, Name = "New root", Type = ObjectType.Group, DocId = DocumentType.BalanceTotal },
            new() { Level = 1, Id = 3, Parent = 999, Name = "Orphan", Type = ObjectType.Point, DocId = DocumentType.Points }
        ]));

        Assert.AreEqual((false, (DateTime?)dateF), (await service.GetArchiveHeaderAsync(ArchivePeriod.Monthly, date, default))!.Value);
        var rows = await service.GetArchivedTreeAsync(ArchivePeriod.Monthly, date);
        CollectionAssert.AreEqual(new[] { "Old root", "Old point" }, rows.Select(row => row.Name).ToArray());
        Assert.AreEqual(1, rows[1].Parent);
        Assert.AreEqual(42.5, rows[1].Ap);
    }

    [TestMethod]
    public async Task SaveArchiveSnapshotAsync_LeavesFrozenArchiveUnchanged()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var factory = CreateFactory(connection);
        await CreateSchemaAsync(factory);
        var service = new ArchiveDataService(factory, NullLogger<ArchiveDataService>.Instance);
        var date = new DateTime(2026, 11, 30);
        var dateF = await service.SaveArchiveSnapshotAsync(ArchivePeriod.Monthly, date,
        [
            new() { Level = 0, Id = 1, Name = "Old root", Type = ObjectType.Group, DocId = DocumentType.BalanceTotal }
        ]);
        await service.SetArchiveFrozenAsync(ArchivePeriod.Monthly, date, true, default);

        await Assert.ThrowsExactlyAsync<ArchiveFrozenException>(() => service.SaveArchiveSnapshotAsync(ArchivePeriod.Monthly, date,
        [
            new() { Level = 0, Id = 1, Name = "New root", Type = ObjectType.Group, DocId = DocumentType.BalanceTotal }
        ]));

        Assert.AreEqual((true, (DateTime?)dateF), (await service.GetArchiveHeaderAsync(ArchivePeriod.Monthly, date, default))!.Value);
        Assert.AreEqual("Old root", (await service.GetArchivedTreeAsync(ArchivePeriod.Monthly, date)).Single().Name);
    }

    [TestMethod]
    public async Task SaveArchiveSnapshotAsync_ReportsCommitFailureAsUnconfirmed()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var schemaFactory = CreateFactory(connection);
        await CreateSchemaAsync(schemaFactory);
        var interceptor = new CommitFailureInterceptor();
        var service = new ArchiveDataService(CreateFactory(connection, interceptor), NullLogger<ArchiveDataService>.Instance);
        var date = new DateTime(2026, 11, 30);

        await Assert.ThrowsExactlyAsync<ArchiveSaveNotConfirmedException>(() => service.SaveArchiveSnapshotAsync(ArchivePeriod.Monthly, date,
        [
            new() { Level = 0, Id = 1, Name = "Root", Type = ObjectType.Group, DocId = DocumentType.BalanceTotal }
        ]));

        Assert.AreEqual(1, interceptor.Commits);
        Assert.IsTrue(await service.ArchiveExistsAsync(ArchivePeriod.Monthly, date));
    }

    private static TestContextFactory CreateFactory(SqliteConnection connection, params IInterceptor[] interceptors)
    {
        var options = new DbContextOptionsBuilder<ArchivesContext>()
            .UseSqlite(connection)
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking)
            .AddInterceptors(interceptors)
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

    private class CommitFailureInterceptor : DbTransactionInterceptor
    {
        public int Commits { get; private set; }

        public override Task TransactionCommittedAsync(
            DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
        {
            Commits++;
            throw new TimeoutException("Commit acknowledgement was lost.");
        }
    }
}
