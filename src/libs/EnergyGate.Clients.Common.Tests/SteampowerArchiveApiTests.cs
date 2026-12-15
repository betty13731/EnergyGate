using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Services;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Extensions;
using EnergyGate.Core.BusinessLogic.Services;
using EnergyGate.Core.BusinessLogic.Steampower;
using EnergyGate.Core.DataAccess.Context;
using EnergyGate.WebApi;
using Microsoft.AspNetCore.Builder;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using System.Data.Common;
using System.Net;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class SteampowerArchiveApiTests
{
    [TestMethod]
    public async Task SaveArchiveTree_ValidatesBeforeReplacementAndWaitsForCommit()
    {
        var builder = WebApplication.CreateBuilder();
        var archive = new ArchiveService();
        builder.Services.AddSingleton<ISteampowerArchiveSnapshotService>(archive);
        builder.Services.AddEnergyGateCoreServices(builder.Configuration);
        await using var app = builder.Build();
        app.MapEnergyGateApi();
        app.Urls.Add("http://127.0.0.1:0");
        await app.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        IDataGateway gateway = new HttpDataGateway(client);
        var period = new ReportPeriod(new DateTime(2024, 2, 29), ArchivePeriod.Monthly);
        var root = new MeasurementNodeDto { Id = 1, Name = "Группа", Type = ObjectType.Group };
        var point = new MeasurementNodeDto
        {
            Id = 2, ParentId = 1, Level = 1, Name = "Точка", Type = ObjectType.Point,
            Data = DataType.Energy, Accounting = 17.25
        };

        async Task Reject(ReportPeriod selected, params MeasurementNodeDto[] nodes)
        {
            var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => gateway.SaveArchiveTreeAsync(nodes, selected));
            Assert.AreEqual(HttpStatusCode.BadRequest, error.StatusCode);
        }

        await Reject(period);
        await Reject(period with { Choice = ArchivePeriod.FirstDecade }, root);
        await Reject(new ReportPeriod(new DateTime(2024, 7, 31), ArchivePeriod.FirstDecade), root);
        await Reject(period, root, root);
        await Reject(period, point);
        await Reject(period, new MeasurementNodeDto { Id = 1, ParentId = 2, Name = "Цикл" }, point);
        await Reject(period, new MeasurementNodeDto { Name = "Нет ID" });
        Assert.AreEqual(0, archive.Calls);

        var save = gateway.SaveArchiveTreeAsync([root, point], period);
        await archive.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.IsFalse(save.IsCompleted);
        archive.Committed.SetResult();
        await save;
        Assert.AreEqual(period, archive.Period);
        Assert.AreEqual(2, archive.Nodes.Count);
        Assert.AreEqual(17.25, archive.Nodes[1].Accounting);
        Assert.AreEqual(DataType.Energy, archive.Nodes[1].Data);

        var failure = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => gateway.SaveArchiveTreeAsync([root], period));
        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, failure.StatusCode);
        var missing = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => gateway.SaveArchiveTreeAsync([root], period));
        Assert.AreEqual(HttpStatusCode.Conflict, missing.StatusCode);
        StringAssert.Contains(missing.Message, "archive_period_not_found");
        Assert.AreEqual(3, archive.Calls);
    }

    [TestMethod]
    public async Task SaveArchiveTree_AcceptedDoesNotConfirmPersistence()
    {
        using var client = new HttpClient(new AcceptedHandler()) { BaseAddress = new Uri("http://localhost") };
        var gateway = new HttpDataGateway(client);
        var period = new ReportPeriod(new DateTime(2024, 2, 10), ArchivePeriod.FirstDecade);
        var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(() =>
            gateway.SaveArchiveTreeAsync([new MeasurementNodeDto { Id = 1, Name = "Группа" }], period));
        Assert.AreEqual(HttpStatusCode.Accepted, error.StatusCode);
    }

    [TestMethod]
    public async Task DeleteArchive_RemovesOnlySelectedPeriodAndRollsBackOnHeaderFailure()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var factory = new PooledDbContextFactory<ArchivesContext>(
            new DbContextOptionsBuilder<ArchivesContext>().UseSqlite(connection).Options);
        await using var db = await factory.CreateDbContextAsync();
        await db.Database.EnsureCreatedAsync();
        var builder = WebApplication.CreateBuilder();
        var cache = new RecordingCache();
        builder.Services.AddSingleton<ISteampowerCalculationCache>(cache);
        builder.Services.AddEnergyGateCoreServices(builder.Configuration);
        builder.Services.AddSingleton<IDbContextFactory<ArchivesContext>>(factory);
        await using var app = builder.Build();
        app.MapEnergyGateApi();
        app.Urls.Add("http://127.0.0.1:0");
        await app.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        IDataGateway gateway = new HttpDataGateway(client);
        var archive = app.Services.GetRequiredService<IArchiveDataService>();
        var period = new ReportPeriod(new DateTime(2024, 2, 29), ArchivePeriod.Monthly);
        var other = period with { Date = new DateTime(2024, 1, 31) };
        foreach (var item in new[] { period, other })
            await archive.SaveArchiveSnapshotAsync(item.Choice, item.Date,
            [
                new() { Id = 1, Name = "Группа", Type = ObjectType.Group },
                new() { Id = 2, Parent = 1, Level = 1, Name = "Точка", Type = ObjectType.Point }
            ]);

        var invalid = await Assert.ThrowsExactlyAsync<HttpRequestException>(() =>
            gateway.DeleteArchiveTreeAsync(period with { Choice = ArchivePeriod.FirstDecade }));
        Assert.AreEqual(HttpStatusCode.BadRequest, invalid.StatusCode);
        await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER fail_header BEFORE DELETE ON archs BEGIN SELECT RAISE(ABORT, 'test'); END");
        var failure = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => gateway.DeleteArchiveTreeAsync(period));
        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, failure.StatusCode);
        Assert.AreEqual(4, await db.ArchTreeSchema.CountAsync());
        Assert.AreEqual(2, await db.Archs.CountAsync());
        Assert.AreEqual(0, cache.Removed.Count);

        await db.Database.ExecuteSqlRawAsync("DROP TRIGGER fail_header");
        Assert.AreEqual(2, await gateway.DeleteArchiveTreeAsync(period));
        Assert.IsFalse(await archive.ArchiveExistsAsync(period.Choice, period.Date));
        Assert.IsTrue(await archive.ArchiveExistsAsync(other.Choice, other.Date));
        Assert.AreEqual(2, (await archive.GetArchivedTreeAsync(other.Choice, other.Date)).Count);
        Assert.AreEqual(2, await db.ArchTreeSchema.CountAsync());
        Assert.IsTrue(cache.Removed.Count > 0 && cache.Removed.All(key => key.EndsWith(":Monthly:2024-02-29")));
        Assert.AreEqual(0, await gateway.DeleteArchiveTreeAsync(period));
    }

    [TestMethod]
    public async Task DeleteArchive_AcceptedDoesNotConfirmDeletion()
    {
        using var client = new HttpClient(new AcceptedHandler()) { BaseAddress = new Uri("http://localhost") };
        IDataGateway gateway = new HttpDataGateway(client);
        var period = new ReportPeriod(new DateTime(2024, 2, 29), ArchivePeriod.Monthly);
        var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => gateway.DeleteArchiveTreeAsync(period));
        Assert.AreEqual(HttpStatusCode.Accepted, error.StatusCode);
    }

    private class RecordingCache : ISteampowerCalculationCache
    {
        public List<string> Removed { get; } = [];
        public Task RemoveAsync(IReadOnlyList<string> keys, CancellationToken cancellationToken)
        {
            Removed.AddRange(keys);
            return Task.CompletedTask;
        }

        public Task<T?> TryGetAsync<T>(string key, TimeSpan lifetime, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<T?> TryGetPermanentAsync<T>(string key, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task StoreAsync<T>(string key, T value, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task ClearAllAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private class AcceptedHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.Accepted));
    }

    private class ArchiveService : ISteampowerArchiveSnapshotService
    {
        public int Calls;
        public ReportPeriod? Period;
        public IReadOnlyList<MeasurementNodeDto> Nodes = [];
        public TaskCompletionSource Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Committed = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task ReplaceArchiveTreeAsync(IReadOnlyList<MeasurementNodeDto> nodes, ReportPeriod period, CancellationToken cancellationToken)
        {
            if (++Calls == 2) throw new DatabaseException();
            if (Calls == 3) throw new ArchivePeriodNotFoundException();
            Period = period;
            Nodes = nodes;
            Started.TrySetResult();
            return Committed.Task.WaitAsync(cancellationToken);
        }

        public Task SaveArchiveSnapshotAsync(IReadOnlyList<MeasurementNodeDto> nodes, ReportPeriod period, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<int> DeleteArchiveTreeAsync(ReportPeriod period, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<int> DeleteArchiveTreeDataAsync(ReportPeriod period, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task ClearCalculationCacheAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task ClearPeriodCalculationCacheAsync(ReportPeriod period, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private class DatabaseException : DbException { }
}
