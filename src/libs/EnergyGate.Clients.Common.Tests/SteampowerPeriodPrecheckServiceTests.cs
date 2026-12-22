using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Services;
using EnergyGate.Core.BusinessLogic.Steampower;
using EnergyGate.Core.DataAccess.Context;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class SteampowerPeriodPrecheckServiceTests
{
    [TestMethod]
    public async Task PrecheckPeriodAsync_ReportsDatabaseArchiveWithoutCachedData()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ArchivesContext>()
            .UseSqlite(connection)
            .Options;
        var factory = new TestContextFactory(options);
        await using (var context = await factory.CreateDbContextAsync())
            await context.Database.EnsureCreatedAsync();

        var archiveData = new ArchiveDataService(factory, NullLogger<ArchiveDataService>.Instance);
        var period = new ReportPeriod(new DateTime(2026, 12, 4), ArchivePeriod.Monthly);
        await archiveData.SaveArchiveSnapshotAsync(
            period.Choice,
            period.Date,
            [new ArchiveTreeDataDto { Level = 0, Id = 1, Name = "Root", Type = ObjectType.Group, DocId = DocumentType.BalanceTotal }]);
        var service = new SteampowerPeriodPrecheckService(archiveData);

        var result = await service.PrecheckPeriodAsync(period);

        Assert.IsTrue(result.HasArchiveInDatabase);
        Assert.IsFalse(result.HasArchivedWorkspaceInCache);
        Assert.IsFalse(result.HasPeriodCache);
    }

    private sealed class TestContextFactory(DbContextOptions<ArchivesContext> options) : IDbContextFactory<ArchivesContext>
    {
        public ArchivesContext CreateDbContext() => new(options);

        public Task<ArchivesContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(CreateDbContext());
    }
}
