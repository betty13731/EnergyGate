using EnergyGate.Core.BusinessLogic.Steampower;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.HostBuilderExtensions;
using EnergyGate.Clients.Common.Services;
using EnergyGate.Clients.Common.Services.Steampower;
using EnergyGate.Common.Enums;
using EnergyGate.Common.Options;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Services;
using EnergyGate.WebApi;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MySqlConnector;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class SteampowerDockerInputTests
{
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
        await VerifyAsync(new ClientService(direct, app.Services.GetRequiredService<ISteampowerCalculationWorkflowService>()), db, readings, 2076121511);
        await VerifyAsync(new ClientService(api, api), db, readings, 2076121512);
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
            var unified = UnifiedCalculationEngine.Calculate(UnifiedCalculationWorkspace.FromWorkspace(nodes));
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
}
