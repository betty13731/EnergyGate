using EnergyGate.Clients.Common.Services;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Services;
using EnergyGate.Core.BusinessLogic.Steampower;
using EnergyGate.Core.DataAccess.Context;
using EnergyGate.Core.Domen.Contracts;
using EnergyGate.WebApi;
using Microsoft.AspNetCore.Builder;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class ArchiveCompletenessTests
{
    [TestMethod]
    [DataRow(false, "empty", false)]
    [DataRow(true, "empty", true)]
    [DataRow(true, "gap", false)]
    [DataRow(false, "start", false)]
    [DataRow(false, "complete", true)]
    public async Task NewArchive_ChecksSnapshotBeforeConfirmation(bool http, string scenario, bool accept)
    {
        var start = new DateTime(2026, 11, 1);
        var period = new ReportPeriod(start.AddDays(9), ArchivePeriod.FirstDecade);
        var hours = Enumerable.Range(0, 240).Select(i => new PowerReadingDto(1, start.AddHours(i), 0)).ToList();
        if (scenario == "gap") hours[12] = hours[0] with { Date = start.AddMinutes(30) };
        var points = new SteampowerDailyMeasurementServiceTests.RecordingPointDataService
        {
            RunReadings = new(scenario == "empty" ? [] : hours, [], [],
                scenario == "start" ? [] : [new(2, start, 0)], [new(1, start, 0)],
                scenario == "empty" ? [] : [new(1, period.Date, 0), new(2, period.Date, 0)])
        };
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var factory = new PooledDbContextFactory<ArchivesContext>(
            new DbContextOptionsBuilder<ArchivesContext>().UseSqlite(connection).Options);
        await using var db = await factory.CreateDbContextAsync();
        await db.Database.EnsureCreatedAsync();
        var builder = DevelopmentTestApi.CreateBuilder();
        builder.Services.AddSingleton<ISteampowerCalculationAuditService>(new SnapshotAudit());
        builder.Services.AddSingleton<IDbContextFactory<ArchivesContext>>(factory);
        builder.Services.AddSingleton<IPointDataService>(points);
        builder.Services.AddSingleton<IVirtualPortService>(new Ports());
        await using var app = builder.Build();
        app.MapEnergyGateApi();
        app.Urls.Add("http://127.0.0.1:0");
        await app.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        ISteampowerCalculationWorkflowService service = http
            ? new HttpDataGateway(client)
            : app.Services.GetRequiredService<ISteampowerCalculationWorkflowService>();

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var progress = new List<SteampowerCalculationProgress>();
        var prompts = 0;
        var result = await service.RunAsync(period, false, CalculationStructureChoice.CurrentTree, async (_, message) =>
        {
            prompts++;
            Assert.IsTrue(progress.Any(item => item.Details.Contains("Получено узлов")));
            Assert.AreEqual(1, points.RunLoads);
            Assert.AreEqual(0, await db.Archs.CountAsync());
            Assert.AreEqual(scenario != "complete", message.Contains("Неполные показания"));
            if (scenario == "empty")
            {
                StringAssert.Contains(message, "без профиля: 1");
                StringAssert.Contains(message, "без конечного показания: 2");
            }
            if (scenario == "gap") StringAssert.Contains(message, "с пропусками по часам: 1");
            if (scenario == "start") StringAssert.Contains(message, "без начального показания: 1");
            return accept;
        }, progress.Add, timeout.Token);
        Assert.AreEqual(1, prompts);
        Assert.AreEqual(1, points.RunLoads);
        Assert.IsNotNull(result);
        Assert.IsNotEmpty(result.Workspace);
        Assert.AreEqual(accept, result.HasArchive);
        Assert.AreEqual(accept, result.SaveNewArchive);
        Assert.AreEqual(accept, await db.Archs.AnyAsync());
        Assert.AreEqual(accept, await db.ArchTreeSchema.AnyAsync());
        if (accept) Assert.AreEqual(scenario == "complete" ? 0 : 1, result!.Warnings);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ReplaceArchive_SameResultOnDeclineFailureAndCommit(bool http)
    {
        var period = new ReportPeriod(new DateTime(2026, 11, 10), ArchivePeriod.FirstDecade);
        var points = new SteampowerDailyMeasurementServiceTests.RecordingPointDataService
        {
            RunReadings = new([new(1, period.Date, 42)], [], [], [], [], [])
        };
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var factory = new PooledDbContextFactory<ArchivesContext>(
            new DbContextOptionsBuilder<ArchivesContext>().UseSqlite(connection).Options);
        await using var db = await factory.CreateDbContextAsync();
        await db.Database.EnsureCreatedAsync();
        var builder = DevelopmentTestApi.CreateBuilder();
        builder.Services.AddSingleton<ISteampowerCalculationAuditService>(new SnapshotAudit());
        builder.Services.AddSingleton<IDbContextFactory<ArchivesContext>>(factory);
        builder.Services.AddSingleton<IPointDataService>(points);
        builder.Services.AddSingleton<IVirtualPortService>(new Ports());
        await using var app = builder.Build();
        app.MapEnergyGateApi();
        app.Urls.Add("http://127.0.0.1:0");
        await app.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        ISteampowerCalculationWorkflowService service = http
            ? new HttpDataGateway(client)
            : app.Services.GetRequiredService<ISteampowerCalculationWorkflowService>();
        var archive = app.Services.GetRequiredService<IArchiveDataService>();
        await archive.SaveArchiveSnapshotAsync(period.Choice, period.Date,
            [new() { Id = 50, Name = "До замены", Type = ObjectType.Group }]);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        async Task<SteampowerCalculationWorkflowResult> Run(CalculationStructureChoice choice, bool replace, bool accept)
        {
            var prompts = 0;
            var result = await service.RunAsync(period, replace, choice, async (_, message) =>
            {
                prompts++;
                Assert.AreEqual(50, (await db.ArchTreeSchema.AsNoTracking().SingleAsync()).Id);
                StringAssert.Contains(message, "Заменить");
                return accept;
            }, _ => { }, timeout.Token);
            Assert.IsNotNull(result);
            Assert.AreEqual(replace ? 1 : 0, prompts);
            Assert.AreEqual(choice, result.StructureChoice);
            Assert.IsTrue(result.HasArchive);
            return result;
        }

        await service.SetArchiveFrozenAsync(period, true, timeout.Token);
        Assert.IsTrue((await service.PrecheckPeriodAsync(period)).IsFrozen);
        await Run(CalculationStructureChoice.StoredArchive, false, false);
        foreach (var blocked in new[] { CalculationStructureChoice.CurrentTree, CalculationStructureChoice.ArchivedTree })
            Assert.IsNull(await service.RunAsync(period, true, blocked, (_, _) => throw new AssertFailedException(),
                _ => { }, timeout.Token));
        await Assert.ThrowsExactlyAsync<ArchiveFrozenException>(() =>
            archive.DeleteArchiveSnapshotAsync(period.Choice, period.Date));
        await Assert.ThrowsExactlyAsync<ArchiveFrozenException>(() =>
            archive.ReplaceArchiveTreeAsync(period.Choice, period.Date, []));
        await service.SetArchiveFrozenAsync(period, false, timeout.Token);
        Assert.IsFalse((await service.PrecheckPeriodAsync(period)).IsFrozen);

        foreach (var choice in new[] { CalculationStructureChoice.StoredArchive, CalculationStructureChoice.ArchivedTree })
            await Run(choice, false, false);
        var original = await Run(CalculationStructureChoice.CurrentTree, false, false);
        static string Values(SteampowerCalculationWorkflowResult result) =>
            System.Text.Json.JsonSerializer.Serialize(new { result.Workspace, result.Templates, result.DailyMeasurements });
        var declined = await Run(CalculationStructureChoice.CurrentTree, true, false);
        Assert.AreEqual(Values(original), Values(declined));
        await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER fail_archive BEFORE INSERT ON arch_tree_schema BEGIN SELECT RAISE(ABORT, 'test'); END");
        var failed = await Run(CalculationStructureChoice.CurrentTree, true, true);
        Assert.AreEqual(Values(original), Values(failed));
        Assert.IsFalse(failed.SaveNewArchive);
        Assert.IsFalse(string.IsNullOrWhiteSpace(failed.ErrorMessage));
        Assert.AreEqual(50, (await db.ArchTreeSchema.AsNoTracking().SingleAsync()).Id);
        await db.Database.ExecuteSqlRawAsync("DROP TRIGGER fail_archive");
        var saved = await Run(CalculationStructureChoice.CurrentTree, true, true);
        Assert.AreEqual(Values(original), Values(saved));
        Assert.IsTrue(saved.SaveNewArchive);
        Assert.AreEqual(1, await db.Archs.CountAsync());
        Assert.IsFalse(await db.ArchTreeSchema.AnyAsync(row => row.Id == 50));
        Assert.AreEqual(saved.Workspace.Count, await db.ArchTreeSchema.CountAsync());
    }

    private class SnapshotAudit : ISteampowerCalculationAuditService
    {
        public Task<CalculationAuditReport> AuditArchiveCalculationFromSnapshotAsync(CalculationSnapshot snapshot, CancellationToken cancellationToken) =>
            Task.FromResult(new CalculationAuditReport(snapshot.Period.Date, snapshot.Period.Choice.ToString(), snapshot.ArchiveFound, [], [], PointStateChanges: []));
        public Task<PointStateAuditReport> AuditArchivePointStateAsync(ReportPeriod period, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private class Ports : IVirtualPortService
    {
        public Task<IEnumerable<VirtualPortDto>?> GetAllPorts(CancellationToken Cancel) =>
            Task.FromResult<IEnumerable<VirtualPortDto>?>([new() { Name = "Port", AccPoints = [
                new() { Id = 1, Name = "Power", Data = DataType.Power, IsPoll = true },
                new() { Id = 2, Name = "Energy", Data = DataType.Energy, IsPoll = true },
                new() { Id = 3, Name = "Manual", Data = DataType.Power, IsPoll = true, Auto = false },
                new() { Id = 4, Name = "Stopped", Data = DataType.Power, IsPoll = false }
            ] }]);
        public Task<IReadOnlyList<VirtualPortDto>> GetPortsWithCounterCountsAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public IAsyncEnumerable<VirtualPortAvailabilityDto> CheckPortAvailabilityAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<PortCounterDto>> GetPortCountersAsync(int portId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task ApplyPortCoordinatesAsync(int portId, PortCoordinatesAction action, SchematicPortCoordinates? coordinates, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task UpdatePoints(IEnumerable<AccPointDto>? range, CancellationToken Cancel) => throw new NotSupportedException();
    }
}
