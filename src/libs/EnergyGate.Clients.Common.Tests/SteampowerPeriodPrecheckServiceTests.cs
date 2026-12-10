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
    public async Task PrecheckPeriodAsync_CombinesArchiveAndPeriodCacheState()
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
        var cache = new RecordingCalculationCache();
        var service = new SteampowerPeriodPrecheckService(archiveData, cache);

        var result = await service.PrecheckPeriodAsync(period);

        Assert.IsTrue(result.HasArchiveInDatabase);
        Assert.IsFalse(result.HasArchivedWorkspaceInCache);
        Assert.IsTrue(result.HasPeriodCache);
        Assert.AreEqual(TimeSpan.FromMinutes(1), cache.DailyCacheLifetime);
    }

    private sealed class TestContextFactory(DbContextOptions<ArchivesContext> options) : IDbContextFactory<ArchivesContext>
    {
        public ArchivesContext CreateDbContext() => new(options);

        public Task<ArchivesContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(CreateDbContext());
    }

    private sealed class RecordingCalculationCache : ISteampowerCalculationCache
    {
        public TimeSpan DailyCacheLifetime { get; private set; }

        public Task<T?> TryGetAsync<T>(string key, TimeSpan lifetime, CancellationToken cancellationToken)
        {
            DailyCacheLifetime = lifetime;
            return Task.FromResult<T?>((T)(object)new List<DailyMeasurementDto>());
        }

        public Task<T?> TryGetPermanentAsync<T>(string key, CancellationToken cancellationToken) =>
            Task.FromResult<T?>(default);

        public Task StoreAsync<T>(string key, T value, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task RemoveAsync(IReadOnlyList<string> keys, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task ClearAllAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
