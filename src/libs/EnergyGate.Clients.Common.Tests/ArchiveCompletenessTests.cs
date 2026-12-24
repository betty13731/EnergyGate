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
using System.Net;
using System.Net.Http.Json;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class ArchiveCompletenessTests
{
    [TestMethod]
    [DataRow(false, "empty", false, false)]
    [DataRow(true, "empty", true, false)]
    [DataRow(true, "gap", false, false)]
    [DataRow(false, "start", true, false)]
    [DataRow(true, "gap", true, false)]
    [DataRow(false, "complete", true, false)]
    [DataRow(false, "complete", false, true)]
    [DataRow(true, "complete", false, true)]
    public async Task NewArchive_OnlyExplicitPublicationWritesEvenWithGaps(
        bool http, string scenario, bool publish, bool unifiedCalculation)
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
        if (http && !publish)
        {
            using var response = await client.PostAsJsonAsync(
                "api/steampower/operations?publish=false&structureChoice=CurrentTree", period, timeout.Token);
            Assert.AreEqual(HttpStatusCode.Accepted, response.StatusCode);
            var id = (await response.Content.ReadFromJsonAsync<Dictionary<string, Guid>>(timeout.Token))!["operationId"];
            SteampowerCalculationWorkflowResult? status;
            do
            {
                await Task.Delay(20, timeout.Token);
                status = await service.GetOperationStatusAsync(id, timeout.Token);
            } while (status?.OperationState == "Running");
            Assert.IsNotNull(status);
            Assert.AreEqual("Succeeded", status.OperationState);
            Assert.IsFalse(status.SaveNewArchive);
            using var confirm = await client.PostAsync($"api/steampower/operations/{id}/confirmation?accepted=true", null, timeout.Token);
            Assert.AreEqual(HttpStatusCode.NotFound, confirm.StatusCode);
            Assert.AreEqual(0, await db.Archs.CountAsync());
        }

        var previousLoads = points.RunLoads;
        var result = await service.RunAsync(
            period, publish, CalculationStructureChoice.CurrentTree, progress.Add, timeout.Token, unifiedCalculation);
        Assert.AreEqual(previousLoads + 1, points.RunLoads);
        Assert.IsNotNull(result);
        Assert.IsNotEmpty(result.Workspace);
        var hasUnifiedRoot = result.Workspace.Any(node => node.DocId == DocumentType.BalanceTotal
            && node.ParentId == 0 && node.Type == ObjectType.Object
            && node.Name.Contains("Дебаланс", StringComparison.OrdinalIgnoreCase));
        Assert.AreEqual(unifiedCalculation && hasUnifiedRoot, result.UnifiedWorkspace.Count > 0);
        Assert.AreEqual(publish, result.HasArchive);
        Assert.AreEqual(publish, result.SaveNewArchive);
        Assert.AreEqual(publish, result.DateF.HasValue);
        Assert.AreEqual(publish, await db.Archs.AnyAsync());
        Assert.AreEqual(publish, await db.ArchTreeSchema.AnyAsync());
        Assert.AreEqual(0, result.Warnings);
        Assert.IsTrue(progress.Any(item => item.Details.Contains("Получено узлов")));
        Assert.IsFalse(progress.Any(item => item.Details.Contains("Неполные показания")));
        Assert.AreEqual(publish ? 1 : 0, progress.Count(item => item.Details == "Расчёт сохранён."));
        if (publish)
            Assert.AreEqual((await db.Archs.AsNoTracking().SingleAsync()).DateF, result.DateF);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ReplaceArchive_SameResultOnReadOnlyRunFailureAndCommit(bool http)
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
        async Task<SteampowerCalculationWorkflowResult> Run(CalculationStructureChoice choice, bool publish = false)
        {
            var result = await service.RunAsync(period, publish, choice, _ => { }, timeout.Token);
            Assert.IsNotNull(result);
            Assert.AreEqual(choice, result.StructureChoice);
            Assert.IsTrue(result.HasArchive);
            return result;
        }

        await service.SetArchiveFrozenAsync(period, true, timeout.Token);
        Assert.IsTrue((await service.PrecheckPeriodAsync(period)).IsFrozen);
        var viewed = await Run(CalculationStructureChoice.StoredArchive);
        Assert.IsTrue(viewed.IsFrozen);
        Assert.IsFalse(viewed.SaveNewArchive);
        Assert.IsNotNull(viewed.DateF);
        foreach (var blocked in new[] { CalculationStructureChoice.CurrentTree, CalculationStructureChoice.ArchivedTree })
            Assert.IsNull(await service.RunAsync(period, true, blocked,
                _ => { }, timeout.Token));
        await Assert.ThrowsExactlyAsync<ArchiveFrozenException>(() =>
            archive.DeleteArchiveSnapshotAsync(period.Choice, period.Date));
        await Assert.ThrowsExactlyAsync<ArchiveFrozenException>(() =>
            archive.SaveArchiveSnapshotAsync(period.Choice, period.Date, [new() { Id = 2 }]));
        await service.SetArchiveFrozenAsync(period, false, timeout.Token);
        Assert.IsFalse((await service.PrecheckPeriodAsync(period)).IsFrozen);

        foreach (var choice in new[] { CalculationStructureChoice.StoredArchive, CalculationStructureChoice.ArchivedTree })
        {
            var opened = await Run(choice);
            Assert.AreEqual(viewed.DateF, opened.DateF);
            Assert.IsFalse(opened.SaveNewArchive);
        }
        var original = await Run(CalculationStructureChoice.CurrentTree);
        static string Values(SteampowerCalculationWorkflowResult result) =>
            System.Text.Json.JsonSerializer.Serialize(new { result.Workspace, result.Templates, result.DailyMeasurements });
        Assert.AreEqual(50, (await db.ArchTreeSchema.AsNoTracking().SingleAsync()).Id);
        Assert.AreEqual(viewed.DateF, (await db.Archs.AsNoTracking().SingleAsync()).DateF);
        await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER fail_archive BEFORE INSERT ON arch_tree_schema BEGIN SELECT RAISE(ABORT, 'test'); END");
        var failed = await Run(CalculationStructureChoice.CurrentTree, true);
        Assert.AreEqual(Values(original), Values(failed));
        Assert.IsFalse(failed.SaveNewArchive);
        Assert.AreEqual("Failed", failed.OperationState);
        Assert.AreEqual(viewed.DateF, (await db.Archs.AsNoTracking().SingleAsync()).DateF);
        Assert.IsFalse(string.IsNullOrWhiteSpace(failed.ErrorMessage));
        Assert.AreEqual(50, (await db.ArchTreeSchema.AsNoTracking().SingleAsync()).Id);
        await db.Database.ExecuteSqlRawAsync("DROP TRIGGER fail_archive");
        var saved = await Run(CalculationStructureChoice.CurrentTree, true);
        Assert.AreEqual(Values(original), Values(saved));
        Assert.IsTrue(saved.SaveNewArchive);
        Assert.AreEqual(1, await db.Archs.CountAsync());
        Assert.IsFalse(await db.ArchTreeSchema.AnyAsync(row => row.Id == 50));
        Assert.AreEqual(saved.Workspace.Count, await db.ArchTreeSchema.CountAsync());
        var recalculated = await Run(CalculationStructureChoice.ArchivedTree, true);
        Assert.IsTrue(recalculated.SaveNewArchive, recalculated.ErrorMessage);
        Assert.AreEqual(recalculated.DateF, (await Run(CalculationStructureChoice.StoredArchive)).DateF);
        Assert.AreEqual(recalculated.Workspace.Count, await db.ArchTreeSchema.CountAsync());
    }

    private class SnapshotAudit : ISteampowerCalculationAuditService
    {
        public Task<CalculationAuditReport> AuditArchiveCalculationFromSnapshotAsync(CalculationSnapshot snapshot, CancellationToken cancellationToken) =>
            Task.FromResult(new CalculationAuditReport(snapshot.Period.Date, snapshot.Period.Choice.ToString(), snapshot.ArchiveFound, [], [], PointStateChanges: []));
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
