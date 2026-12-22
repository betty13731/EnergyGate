using EnergyGate.Clients.Common.Services;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Services;
using EnergyGate.Core.BusinessLogic.Steampower;
using EnergyGate.Core.DataAccess.Context;
using EnergyGate.WebApi;
using Microsoft.AspNetCore.Builder;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using System.Net;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class ArchiveApiTests
{
    [TestMethod]
    [DataRow("GET", "archive/audit/points")]
    [DataRow("PUT", "archive/tree")]
    [DataRow("DELETE", "archive")]
    public async Task RemovedArchiveRoutesReturnNotFound(string method, string path)
    {
        await using var app = DevelopmentTestApi.CreateBuilder().Build();
        app.MapEnergyGateApi();
        app.Urls.Add("http://127.0.0.1:0");
        await app.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        using var request = new HttpRequestMessage(new HttpMethod(method), $"api/steampower/{path}?date=2024-02-29&choice=Monthly");
        using var response = await client.SendAsync(request);
        Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
    }

    [TestMethod]
    public async Task DeleteArchive_RemovesOnlySelectedPeriodAndRollsBackOnHeaderFailure()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var factory = new PooledDbContextFactory<ArchivesContext>(
            new DbContextOptionsBuilder<ArchivesContext>().UseSqlite(connection)
                .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking).Options);
        await using var db = await factory.CreateDbContextAsync();
        await db.Database.EnsureCreatedAsync();
        var builder = DevelopmentTestApi.CreateBuilder();
        builder.Services.AddSingleton<IDbContextFactory<ArchivesContext>>(factory);
        await using var app = builder.Build();
        app.MapEnergyGateApi();
        app.Urls.Add("http://127.0.0.1:0");
        await app.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        ISteampowerCalculationWorkflowService workflow = new HttpDataGateway(client);
        var archive = app.Services.GetRequiredService<IArchiveDataService>();
        var period = new ReportPeriod(new DateTime(2024, 2, 29), ArchivePeriod.Monthly);
        var other = period with { Date = new DateTime(2024, 1, 31) };
        foreach (var item in new[] { period, other })
            await archive.SaveArchiveSnapshotAsync(item.Choice, item.Date,
            [
                new() { Id = 1, Name = "Группа", Type = ObjectType.Group },
                new() { Id = 2, Parent = 1, Level = 1, Name = "Точка", Type = ObjectType.Point }
            ]);

        await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER fail_header BEFORE DELETE ON archs BEGIN SELECT RAISE(ABORT, 'test'); END");
        await Assert.ThrowsExactlyAsync<SqliteException>(() => archive.DeleteArchiveSnapshotAsync(period.Choice, period.Date));
        Assert.AreEqual(4, await db.ArchTreeSchema.CountAsync());
        Assert.AreEqual(2, await db.Archs.CountAsync());

        await db.Database.ExecuteSqlRawAsync("DROP TRIGGER fail_header");
        Assert.AreEqual(2, await archive.DeleteArchiveSnapshotAsync(period.Choice, period.Date));
        Assert.IsFalse(await archive.ArchiveExistsAsync(period.Choice, period.Date));
        Assert.IsTrue(await archive.ArchiveExistsAsync(other.Choice, other.Date));
        Assert.AreEqual(2, (await archive.GetArchivedTreeAsync(other.Choice, other.Date)).Count);
        Assert.AreEqual(2, await db.ArchTreeSchema.CountAsync());
        Assert.AreEqual(0, await archive.DeleteArchiveSnapshotAsync(period.Choice, period.Date));

        var missing = await Assert.ThrowsExactlyAsync<HttpRequestException>(() =>
            workflow.SetArchiveFrozenAsync(period, true, CancellationToken.None));
        Assert.AreEqual(HttpStatusCode.Conflict, missing.StatusCode);
        await workflow.SetArchiveFrozenAsync(other, true, CancellationToken.None);
        await Assert.ThrowsExactlyAsync<ArchiveFrozenException>(() => archive.DeleteArchiveSnapshotAsync(other.Choice, other.Date));
        Assert.AreEqual(2, (await archive.GetArchivedTreeAsync(other.Choice, other.Date)).Count);
        await workflow.SetArchiveFrozenAsync(other, false, CancellationToken.None);
    }
}
