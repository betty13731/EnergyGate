using EnergyGate.Core.BusinessLogic.Steampower;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.HostBuilderExtensions;
using EnergyGate.Clients.Common.Services;
using EnergyGate.Clients.Common.Services.Steampower;
using EnergyGate.Common.Enums;
using EnergyGate.Common.Options;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Services;
using EnergyGate.WebApi;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using MySqlConnector;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class SteampowerDockerInputTests
{
    [TestMethod, TestCategory("MySqlDocker")]
    public async Task UnifiedAudit_ReadsThreeDevelopmentArchivesWithoutWriting()
    {
        if (!Guid.TryParse(Environment.GetEnvironmentVariable("EG_DOCKER_UUID"), out var expected))
            Assert.Inconclusive("Требуется MySQL Docker Development.");
        var builder = DevelopmentTestApi.CreateBuilder(useLocalDocker: true, archiveDatabase: "askpe1");
        await using var app = builder.Build();
        Assert.IsTrue(app.Environment.IsDevelopment());
        var options = app.Services.GetRequiredService<ArchiveDbOptions>();
        Assert.AreEqual(("127.0.0.1", 3307, "askpe1"), (options.Server, options.Port, options.Database));
        await using var db = new MySqlConnection(options.GetConnectionString());
        await db.OpenAsync();
        await using var identity = new MySqlCommand("SELECT @@server_uuid", db);
        Assert.AreEqual(expected, Guid.Parse((string)(await identity.ExecuteScalarAsync())!));
        var workflow = app.Services.GetRequiredService<ISteampowerCalculationWorkflowService>();
        ReportPeriod[] periods =
        [
            new(new DateTime(2026, 11, 30), ArchivePeriod.Monthly),
            new(new DateTime(2026, 12, 10), ArchivePeriod.FirstDecade),
            new(new DateTime(2026, 12, 20), ArchivePeriod.SecondDecade)
        ];
        foreach (var period in periods)
        {
            var header = await workflow.PrecheckPeriodAsync(period);
            var result = await workflow.RunAsync(period, false, CalculationStructureChoice.StoredArchive,
                _ => { }, unifiedCalculation: true);
            Assert.IsNotNull(result);
            Assert.IsNotNull(result.Audit);
            var rows = result.Audit.Rows;
            Console.WriteLine($"CHECK {period.Date:d} frozen={result.IsFrozen} fields={rows.Count} diff={result.Differences} warnings={result.Warnings} balance={result.UnifiedWorkspace.Single(n => n.Id == 300001).TotalValue}");
            foreach (var row in rows.Where(r => r.HasChanged).Take(3)) Console.WriteLine($"CHECK {row}");
            Assert.IsTrue(rows.Any(r => r.NodeId == 300001 && r.Field == "ApP"));
            Assert.IsTrue(rows.Any(r => r.IsPointAccounting));
            Assert.AreEqual(result.UnifiedWorkspace.Count, rows.Where(r => !r.IsPoint).Select(r => r.NodeId).Distinct().Count());
            Assert.IsFalse(result.SaveNewArchive);
            var after = await workflow.PrecheckPeriodAsync(period);
            Assert.AreEqual((header.DateF, header.IsFrozen), (after.DateF, after.IsFrozen));
            // The saved archive snapshots intentionally retain their previous tree structure.
            Assert.AreEqual(0, result.Warnings);
        }
    }

    [TestMethod, TestCategory("MySqlDocker")]
    public async Task UnifiedCalculation_ToskContainsThermalPlantAndKrasnenkoe()
    {
        if (!Guid.TryParse(Environment.GetEnvironmentVariable("EG_DOCKER_UUID"), out var expected))
            Assert.Inconclusive("Требуется MySQL Docker Development.");

        var builder = DevelopmentTestApi.CreateBuilder(useLocalDocker: true, archiveDatabase: "askpe1");
        await using var app = builder.Build();
        Assert.IsTrue(app.Environment.IsDevelopment());
        var options = app.Services.GetRequiredService<DbConnectionOptions>();
        var archive = app.Services.GetRequiredService<ArchiveDbOptions>();
        Assert.AreEqual(("127.0.0.1", 3307, "askpe"), (options.Server, options.Port, options.Database));
        Assert.AreEqual(("127.0.0.1", 3307, "askpe1"), (archive.Server, archive.Port, archive.Database));
        await using var db = new MySqlConnection(options.GetConnectionString());
        await db.OpenAsync();
        await using var identity = new MySqlCommand("SELECT @@server_uuid", db);
        Assert.AreEqual(expected, Guid.Parse((string)(await identity.ExecuteScalarAsync())!));

        var service = app.Services.GetRequiredService<ISteampowerBusinessService>();
        var period = new ReportPeriod(new DateTime(2026, 11, 30), ArchivePeriod.Monthly);
        var snapshot = await service.CreateCalculationRunSnapshotAsync(period, CalculationStructureChoice.CurrentTree);
        await service.LoadCurrentCalculationRunDataAsync(snapshot);
        var (workspace, _) = await service.LoadWorkspaceDataFromSnapshotAsync(snapshot, applyConventionalCalculation: false);

        Assert.AreEqual(300002, workspace.Single(node => node.Id == 100001).ParentId);
        Assert.AreEqual(100001, workspace.Single(node => node.Id == 100004).ParentId);
        Assert.AreEqual(100001, workspace.Single(node => node.Id == 100011).ParentId);
        Assert.AreEqual(7, workspace.Count(node => node.ParentId == 100004));

        var calculated = UnifiedCalculationEngine.Calculate(UnifiedCalculationWorkspace.FromUnifiedTree(workspace));
        Assert.IsTrue(calculated.Any(node => node.Id == 100001));
        Assert.IsTrue(calculated.Any(node => node.Id == 100004));
        Assert.IsTrue(calculated.Any(node => node.Id == 100011));
    }

    [TestMethod, TestCategory("MySqlDocker")]
    public async Task ManualInputs_AreCommittedIndividuallyInDirectAndWebApi()
    {
        if (!Guid.TryParse(Environment.GetEnvironmentVariable("EG_DOCKER_UUID"), out var expected))
            Assert.Inconclusive("Для запуска требуется UUID локального контейнера MySQL Development.");

        Assert.IsFalse(string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("EG_DOCKER_USER")));
        Assert.IsFalse(string.IsNullOrEmpty(Environment.GetEnvironmentVariable("EG_DOCKER_PASSWORD")));
        var builder = DevelopmentTestApi.CreateBuilder(useLocalDocker: true);
        builder.Configuration["Data:Mode"] = "Direct";
        AddServicesHostBuilderExtensions.ConfigureClientDataGateway(builder.Services, builder.Configuration);
        await using var app = builder.Build();
        Assert.IsTrue(app.Environment.IsDevelopment());
        Assert.AreEqual("true", app.Configuration["AppOptions:Development"]);
        Assert.IsInstanceOfType<PointDataService>(app.Services.GetRequiredService<IPointDataService>());
        var options = app.Services.GetRequiredService<DbConnectionOptions>();
        var archive = app.Services.GetRequiredService<ArchiveDbOptions>();
        Assert.AreEqual(("127.0.0.1", 3307, "askpe"), (archive.Server, archive.Port, archive.Database));
        var connection = new MySqlConnectionStringBuilder(options.GetConnectionString());
        Assert.AreEqual(("127.0.0.1", 3307u, "askpe"), (connection.Server, connection.Port, connection.Database));
        await using var db = new MySqlConnection(connection.ConnectionString);
        await db.OpenAsync();
        await using var identity = new MySqlCommand("SELECT @@server_uuid", db);
        Assert.AreEqual(expected, Guid.Parse((string)(await identity.ExecuteScalarAsync())!));

        app.MapEnergyGateApi();
        app.Urls.Add("http://127.0.0.1:0");
        await app.StartAsync();
        using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false })
            { BaseAddress = new Uri(app.Urls.Single()) };
        var api = new HttpDataGateway(http);
        var direct = app.Services.GetRequiredService<IDataGateway>();
        Assert.IsInstanceOfType<DirectPollingDataGateway>(direct.Data);
        var readings = app.Services.GetRequiredService<IPointDataService>();
        await VerifyAsync(new ClientService(direct), db, readings, 2076121511);
        await VerifyAsync(new ClientService(api), db, readings, 2076121512);
    }

    [TestMethod, TestCategory("MySqlDocker")]
    public async Task InputWorkspace_UsesManualDevicesInDirectAndWebApi()
    {
        if (!Guid.TryParse(Environment.GetEnvironmentVariable("EG_DOCKER_UUID"), out var expected))
            Assert.Inconclusive("Для запуска требуется UUID локального контейнера MySQL Development.");

        var builder = DevelopmentTestApi.CreateBuilder(useLocalDocker: true);
        builder.Configuration["Data:Mode"] = "Direct";
        AddServicesHostBuilderExtensions.ConfigureClientDataGateway(builder.Services, builder.Configuration);
        await using var app = builder.Build();
        Assert.IsTrue(app.Environment.IsDevelopment());
        var options = app.Services.GetRequiredService<DbConnectionOptions>();
        var connection = new MySqlConnectionStringBuilder(options.GetConnectionString());
        Assert.AreEqual(("127.0.0.1", 3307u, "askpe"), (connection.Server, connection.Port, connection.Database));
        await using var db = new MySqlConnection(connection.ConnectionString);
        await db.OpenAsync();
        await using var identity = new MySqlCommand("SELECT @@server_uuid", db);
        Assert.AreEqual(expected, Guid.Parse((string)(await identity.ExecuteScalarAsync())!));

        var ids = new List<int>();
        await using (var command = new MySqlCommand(
            "SELECT device_id FROM devices WHERE auto=0x77 AND active=0x79 AND data IN (0x656E65726779,0x706F776572) ORDER BY device_id", db))
        await using (var reader = await command.ExecuteReaderAsync())
            while (await reader.ReadAsync()) ids.Add(reader.GetInt32(0));
        Assert.IsTrue(ids.Count > 0);

        var direct = app.Services.GetRequiredService<IDataGateway>();
        var period = new EnergyGate.Core.BusinessLogic.Steampower.ReportPeriod(
            new DateTime(2026, 12, 10), ArchivePeriod.FirstDecade);
        var local = await direct.LoadInputWorkspaceAsync(period);
        CollectionAssert.AreEqual(ids.ToArray(), local.Points.Select(p => p.Id).Order().ToArray());

        app.MapEnergyGateApi();
        app.Urls.Add("http://127.0.0.1:0");
        await app.StartAsync();
        using var http = new HttpClient(new HttpClientHandler { UseProxy = false })
            { BaseAddress = new Uri(app.Urls.Single()) };
        IDataGateway api = new HttpDataGateway(http);
        var remote = await api.LoadInputWorkspaceAsync(period);
        CollectionAssert.AreEqual(ids.ToArray(), remote.Points.Select(p => p.Id).Order().ToArray());
        Assert.AreEqual(local.Audit.ArchiveFound, remote.Audit.ArchiveFound);
        CollectionAssert.AreEqual(
            local.Points.OrderBy(p => p.Id).Select(p => (p.Id, p.Ap1, p.Ap2, p.Accounting)).ToArray(),
            remote.Points.OrderBy(p => p.Id).Select(p => (p.Id, p.Ap1, p.Ap2, p.Accounting)).ToArray());
    }
    [TestMethod, TestCategory("MySqlDocker")]
    public async Task UnifiedCalculation_ReadsCurrentTreeFromAskpe1AndMatchesLegacyResult()
    {
        if (!Guid.TryParse(Environment.GetEnvironmentVariable("EG_DOCKER_UUID"), out var expected))
            Assert.Inconclusive("Требуется MySQL Docker Development.");

        var builder = DevelopmentTestApi.CreateBuilder(useLocalDocker: true, archiveDatabase: "askpe1");
        var archiveCapture = new CapturingArchiveSnapshotService();
        builder.Services.RemoveAll<IArchiveSnapshotService>();
        builder.Services.AddSingleton<IArchiveSnapshotService>(archiveCapture);
        await using var app = builder.Build();
        Assert.IsTrue(app.Environment.IsDevelopment());
        var dbOptions = app.Services.GetRequiredService<DbConnectionOptions>();
        var archiveOptions = app.Services.GetRequiredService<ArchiveDbOptions>();
        Assert.AreEqual(("127.0.0.1", 3307, "askpe"), (dbOptions.Server, dbOptions.Port, dbOptions.Database));
        Assert.AreEqual(("127.0.0.1", 3307, "askpe1"), (archiveOptions.Server, archiveOptions.Port, archiveOptions.Database));
        await using (var db = new MySqlConnection(dbOptions.GetConnectionString()))
        {
            await db.OpenAsync();
            await using var identity = new MySqlCommand("SELECT @@server_uuid", db);
            Assert.AreEqual(expected, Guid.Parse((string)(await identity.ExecuteScalarAsync())!));
        }

        var service = app.Services.GetRequiredService<ISteampowerBusinessService>();
        var period = new ReportPeriod(new DateTime(2026, 11, 30), ArchivePeriod.Monthly);
        var snapshot = await service.CreateCalculationRunSnapshotAsync(period, CalculationStructureChoice.CurrentTree);
        await service.LoadCurrentCalculationRunDataAsync(snapshot);
        var (conventionalWorkspace, _) = await service.LoadWorkspaceDataFromSnapshotAsync(snapshot);
        var (workspace, _) = await service.LoadWorkspaceDataFromSnapshotAsync(
            snapshot, applyConventionalCalculation: false);
        var unifiedInput = UnifiedCalculationWorkspace.FromUnifiedTree(workspace);
        var treeRows = unifiedInput.TreeNodes;
        var root = treeRows.Single(node => node.ParentId == 0);
        Assert.AreEqual(ObjectType.Object, root.Type);
        StringAssert.Contains(root.Name, "Дебаланс");
        var unified = UnifiedCalculationEngine.Calculate(unifiedInput);
        Assert.AreEqual(treeRows.Count, unified.Count);
        Assert.IsTrue(unified.Any(node => node.TotalValue.HasValue || node.ApPPlus.HasValue || node.ApPMinus.HasValue));

        var legacy = LegacyUnifiedCalculationEngine.Calculate(conventionalWorkspace);
        var calculated = unified.ToDictionary(node => node.Id);
        var legacyById = legacy.ToDictionary(node => node.Id switch
        {
            100003 => 100001, 300007 => 100002, 100400 => 300005, _ => node.Id
        });
        CollectionAssert.AreEqual(new[] { 100001, 100002, 100012, 100037, 100462 },
            unified.Where(node => node.ParentId == 300002).Select(node => node.Id).ToArray());
        CollectionAssert.AreEqual(new[] { 300004, 300005 },
            unified.Where(node => node.ParentId == 300003).Select(node => node.Id).ToArray());
        Assert.AreEqual(100001, calculated[100011].ParentId);
        Assert.AreEqual(100001, calculated[100004].ParentId);
        var comparisons = calculated.Keys.Where(legacyById.ContainsKey).ToArray();
        var differences = new List<(int Id, DocumentType DocId, string Fields)>();
        foreach (var id in comparisons)
        {
            var current = calculated[id];
            var saved = legacyById[id];
            var fields = new List<string>();
            if (current.Ap != saved.Ap) fields.Add(nameof(current.Ap));
            if (current.ApP != saved.ApP) fields.Add(nameof(current.ApP));
            if (current.ApPPlus != saved.ApPPlus) fields.Add(nameof(current.ApPPlus));
            if (current.ApPMinus != saved.ApPMinus) fields.Add(nameof(current.ApPMinus));
            if (current.BalP != saved.BalP) fields.Add(nameof(current.BalP));
            if (current.TotalValue != saved.TotalValue) fields.Add(nameof(current.TotalValue));
            if (fields.Count > 0) differences.Add((id, current.DocId, string.Join(',', fields)));
        }
        Assert.AreEqual(legacy.Count, unified.Count);
        CollectionAssert.AreEqual(legacyById.Keys.Order().ToArray(),
            unified.Select(node => node.Id).Order().ToArray());
        Assert.AreEqual(0, differences.Count,
            string.Join(Environment.NewLine, differences.Select(item => $"{item.Id} {item.DocId}: {item.Fields}")));
        Console.WriteLine($"Unified current tree: rows={treeRows.Count}; root={root.Id}; calculated={unified.Count(node => node.TotalValue.HasValue || node.ApPPlus.HasValue || node.ApPMinus.HasValue)}; legacy={legacy.Count}; compared={comparisons.Length}; fieldDifferences={differences.Count}");
        var expectedArchiveIds = unified.Select(node => node.Id)
            .Concat(workspace.Where(IsPointSource).Select(node => node.Id)).ToArray();
        Assert.AreEqual(expectedArchiveIds.Length, expectedArchiveIds.Distinct().Count(),
            "Унифицированные узлы и строки-источники точек не должны иметь конфликтующих ID.");

        var directWorkflow = app.Services.GetRequiredService<ISteampowerCalculationWorkflowService>();
        var directResult = await directWorkflow.RunAsync(period, true, CalculationStructureChoice.CurrentTree,
            _ => { }, unifiedCalculation: true);
        Assert.IsNotNull(directResult);
        Assert.IsTrue(directResult.SaveNewArchive);
        CollectionAssert.AreEquivalent(expectedArchiveIds, archiveCapture.SavedIds.Single().ToArray());

        app.MapEnergyGateApi();
        app.Urls.Add("http://127.0.0.1:0");
        await app.StartAsync();
        using var http = new HttpClient(new HttpClientHandler { UseProxy = false })
            { BaseAddress = new Uri(app.Urls.Single()) };
        var apiWorkflow = new HttpDataGateway(http);
        var apiResult = await apiWorkflow.RunAsync(period, true, CalculationStructureChoice.CurrentTree,
            _ => { }, unifiedCalculation: true);
        Assert.IsNotNull(apiResult);
        Assert.IsTrue(apiResult.SaveNewArchive);
        Assert.HasCount(2, archiveCapture.SavedIds);
        CollectionAssert.AreEquivalent(expectedArchiveIds, archiveCapture.SavedIds.Last().ToArray());
    }

    [TestMethod, TestCategory("MySqlDocker")]
    public async Task MonthlyCache_MatchesNovemberCalculations()
    {
        if (!Guid.TryParse(Environment.GetEnvironmentVariable("EG_DOCKER_UUID"), out var expected))
            Assert.Inconclusive("Требуется MySQL Docker Development.");
        var builder = DevelopmentTestApi.CreateBuilder(useLocalDocker: true);
        await using var app = builder.Build();
        Assert.IsTrue(app.Environment.IsDevelopment());
        var options = app.Services.GetRequiredService<DbConnectionOptions>();
        Assert.AreEqual(("127.0.0.1", 3307, "askpe"), (options.Server, options.Port, options.Database));
        await using var db = new MySqlConnection(options.GetConnectionString());
        await db.OpenAsync();
        await using var identity = new MySqlCommand("SELECT @@server_uuid", db);
        Assert.AreEqual(expected, Guid.Parse((string)(await identity.ExecuteScalarAsync())!));
        var service = app.Services.GetRequiredService<ISteampowerBusinessService>();
        foreach (var day in new[] { 10, 20, 30 })
        {
            var period = new ReportPeriod(new DateTime(2026, 11, day),
                day == 10 ? ArchivePeriod.FirstDecade : day == 20 ? ArchivePeriod.SecondDecade : ArchivePeriod.Monthly);
            var started = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var snapshot = await service.CreateCalculationRunSnapshotAsync(period, CalculationStructureChoice.CurrentTree);
            await service.LoadCurrentCalculationRunDataAsync(snapshot);
            var cachePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "EnergyGate", "meter-data.sqlite");
            await using var cache = new Microsoft.Data.Sqlite.SqliteConnection(
                new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder
                { DataSource = cachePath, Mode = Microsoft.Data.Sqlite.SqliteOpenMode.ReadOnly }.ToString());
            await cache.OpenAsync();
            await using var query = cache.CreateCommand();
            query.CommandText = """
                SELECT COUNT(*) FROM power_hourly p JOIN energy_daily e USING(source,month,meter)
                WHERE source=$source AND month=$month AND p.created=e.created AND p.created >= $started
                """;
            query.Parameters.AddWithValue("$source", "127.0.0.1:3307/askpe");
            query.Parameters.AddWithValue("$month", new DateTime(2026, 11, 1).Ticks);
            query.Parameters.AddWithValue("$started", started);
            Assert.IsTrue(Convert.ToInt32(await query.ExecuteScalarAsync()) >=
                snapshot.DevicePoints.Count(p => p.Point.Data is DataType.Energy or DataType.Power));
            var (nodes, _) = await service.LoadWorkspaceDataFromSnapshotAsync(snapshot);
            var daily = await service.LoadDailyMeasurementsFromSnapshotAsync(snapshot);
            var unified = UnifiedCalculationEngine.Calculate(UnifiedCalculationWorkspace.FromUnifiedTree(nodes));
            Assert.IsTrue(daily.Count > 0 && nodes.Count > 0);
            static string Hash(object value) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(value)));
            Console.WriteLine($"RESULT {day} {nodes.Count} {daily.Count} {unified.First().BalP} {Hash(nodes)} {Hash(daily)} {Hash(unified)}");
        }
    }

    [TestMethod, TestCategory("MySqlDocker")]
    public async Task SchemaCache_TracksExternalEditsAndIsolatesCopies()
    {
        if (!Guid.TryParse(Environment.GetEnvironmentVariable("EG_SCHEMA_UUID"), out var expected))
            Assert.Inconclusive("Требуется отдельная копия tree_schema на порту 3319.");
        await using var app = DevelopmentTestApi.CreateBuilder(useLocalDocker: true, loadSandbox: true).Build();
        Assert.IsTrue(app.Environment.IsDevelopment());
        var options = app.Services.GetRequiredService<ArchiveDbOptions>();
        Assert.AreEqual(("127.0.0.1", 3319, "askpe"), (options.Server, options.Port, options.Database));
        await using var db = new MySqlConnection(options.GetConnectionString());
        await db.OpenAsync();
        await using var identity = new MySqlCommand("SELECT @@server_uuid FROM (SELECT COUNT(*) FROM eg_load_sandbox) marker", db);
        Assert.AreEqual(expected, Guid.Parse((string)(await identity.ExecuteScalarAsync())!));
        var service = app.Services.GetRequiredService<IArchiveDataService>();
        var rows = await service.GetTreeSchemaAsync();
        var first = rows.First();
        var original = first.Name;
        first.Name = "local copy";
        var tree = await service.GetCurrentTreeAsync(false);
        Assert.AreEqual(original, tree.Single(n => n.Id == first.Id).Name);
        tree.Single(n => n.Id == first.Id).Name = "calculation copy";
        Assert.AreEqual(original, (await service.GetTreeSchemaAsync()).First().Name);
        await using var update = new MySqlCommand("UPDATE tree_schema SET name=@name WHERE id=@id", db);
        update.Parameters.AddWithValue("@id", first.Id);
        var name = update.Parameters.AddWithValue("@name", Guid.NewGuid().ToString("N"));
        try
        {
            Assert.AreEqual(1, await update.ExecuteNonQueryAsync());
            var copies = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => service.GetCurrentTreeAsync(false)));
            foreach (var copy in copies)
                Assert.AreEqual(name.Value, copy.Single(n => n.Id == first.Id).Name);
        }
        finally
        {
            name.Value = original;
            await update.ExecuteNonQueryAsync();
        }
        Assert.AreEqual(original, (await service.GetTreeSchemaAsync()).First().Name);
    }

    private static async Task VerifyAsync(ClientService client, MySqlConnection db, IPointDataService readings, int id)
    {
        var powerDate = new DateTime(2026, 12, 11);
        var energyStart = new DateTime(2026, 11, 30, 23, 56, 0);
        var energyEnd = new DateTime(2026, 12, 20, 23, 56, 0);
        await using var check = new MySqlCommand("""
            SELECT EXISTS(SELECT 1 FROM devices WHERE device_id=@id)
                 + EXISTS(SELECT 1 FROM energy WHERE device_id=@id)
                 + EXISTS(SELECT 1 FROM power WHERE device_id=@id)
            """, db);
        check.Parameters.AddWithValue("@id", id);
        Assert.AreEqual(0, Convert.ToInt32(await check.ExecuteScalarAsync()));
        try
        {
            foreach (var (type, date) in new[] { (DataType.Energy, energyStart), (DataType.Energy, energyEnd), (DataType.Power, powerDate) })
            {
                await using var read = new MySqlCommand(type == DataType.Energy
                    ? "SELECT ap FROM energy WHERE device_id=@id AND inquiry_datetimestamp=@date AND datetimestamp=@date"
                    : "SELECT ap FROM power WHERE device_id=@id AND datetimestamp=@date AND pi=60 AND bad='N'", db);
                read.Parameters.AddWithValue("@id", id);
                read.Parameters.AddWithValue("@date", date);
                foreach (var value in new[] { 73.2525m, 81.125m, 0m })
                {
                    var period = new ReportPeriod(energyEnd.Date, ArchivePeriod.SecondDecade);
                    Task<CalculationReadings> ReadAsync() =>
                        readings.LoadCalculationRunReadingsAsync([id], [id], [id], period);
                    await ReadAsync();
                    await client.SaveInputAsync(id, date, (double)value, type);
                    // Проверяем SQLite до следующего чтения сервиса, чтобы отличить обновление от удаления.
                    var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "EnergyGate", "meter-data.sqlite");
                    await using var cache = new Microsoft.Data.Sqlite.SqliteConnection(
                        new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder
                        { DataSource = path, Mode = Microsoft.Data.Sqlite.SqliteOpenMode.ReadOnly }.ToString());
                    await cache.OpenAsync();
                    await using var query = cache.CreateCommand();
                    var table = type == DataType.Power ? "power_hourly" : "energy_daily";
                    query.CommandText = $"SELECT payload FROM {table} WHERE source=$source AND meter=$id AND month=$month";
                    query.Parameters.AddWithValue("$source", "127.0.0.1:3307/askpe");
                    query.Parameters.AddWithValue("$id", id);
                    query.Parameters.AddWithValue("$month", new DateTime(2026, 12, 1).Ticks);
                    var payload = (byte[])(await query.ExecuteScalarAsync())!;
                    Assert.IsNotNull(payload);
                    using var json = System.Text.Json.JsonDocument.Parse(payload);
                    var cached = json.RootElement.EnumerateArray().Single(r => r.GetProperty("Date").GetDateTime() == date);
                    Assert.AreEqual((double)value, cached.GetProperty("Ap").GetDouble(), 0.00001);
                    var updated = await ReadAsync();
                    var actual = type == DataType.Power ? updated.PowerReadings.Single().Ap
                        : date == energyStart ? updated.EnergyStartBoundaryReadings.Single().Ap
                        : updated.EndBoundaryReadings.Single().Ap;
                    Assert.AreEqual((double)value, actual, 0.00001);

                    await using var rows = await read.ExecuteReaderAsync();
                    Assert.IsTrue(await rows.ReadAsync());
                    Assert.AreEqual(value, rows.GetDecimal(0));
                    Assert.IsFalse(await rows.ReadAsync());
                    Console.WriteLine($"{id} {type} {value} OK");
                }
            }
        }
        finally
        {
            await using var cleanup = new MySqlCommand("""
                DELETE FROM energy WHERE device_id=@id AND inquiry_datetimestamp IN (@start,@end) AND datetimestamp=inquiry_datetimestamp;
                DELETE FROM power WHERE device_id=@id AND datetimestamp=@date AND pi=60;
                """, db);
            cleanup.Parameters.AddWithValue("@id", id);
            cleanup.Parameters.AddWithValue("@date", powerDate);
            cleanup.Parameters.AddWithValue("@start", energyStart);
            cleanup.Parameters.AddWithValue("@end", energyEnd);
            await cleanup.ExecuteNonQueryAsync();
            Assert.AreEqual(0, Convert.ToInt32(await check.ExecuteScalarAsync()));
        }
    }

    private static bool IsPointSource(MeasurementNodeDto node) =>
        node.Type == ObjectType.Point && node.DocId is DocumentType.Points or DocumentType.None;

    private sealed class CapturingArchiveSnapshotService : IArchiveSnapshotService
    {
        private readonly System.Collections.Concurrent.ConcurrentQueue<IReadOnlyList<int>> savedIds = new();

        public IReadOnlyList<IReadOnlyList<int>> SavedIds => savedIds.ToArray();

        public Task<DateTime> SaveArchiveSnapshotAsync(
            IReadOnlyList<MeasurementNodeDto> nodes,
            ReportPeriod period,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            savedIds.Enqueue(nodes.Select(node => node.Id).ToArray());
            return Task.FromResult(DateTime.UtcNow);
        }

        public Task SetArchiveFrozenAsync(ReportPeriod period, bool frozen, CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }
}
