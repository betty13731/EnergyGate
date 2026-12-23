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
public class MeterConcurrencyTests
{
    [TestMethod, TestCategory("MySqlDocker")]
    public async Task MeterConcurrency_DirectAndWebApi()
    {
        if (!Guid.TryParse(Environment.GetEnvironmentVariable("EG_LOAD_UUID"), out var uuid))
            Assert.Inconclusive("Требуется отдельный контейнер eg-load-dev на порту 3319.");
        var builder = DevelopmentTestApi.CreateBuilder(useLocalDocker: true, loadSandbox: true);
        builder.Configuration["Data:Mode"] = "Direct";
        AddServicesHostBuilderExtensions.ConfigureClientDataGateway(builder.Services, builder.Configuration);
        await using var app = builder.Build();
        Assert.IsTrue(app.Environment.IsDevelopment());
        var options = app.Services.GetRequiredService<DbConnectionOptions>();
        var archive = app.Services.GetRequiredService<ArchiveDbOptions>();
        Assert.AreEqual(("127.0.0.1", 3319, "askpe"), (options.Server, options.Port, options.Database));
        Assert.AreEqual((options.Server, options.Port, options.Database), (archive.Server, archive.Port, archive.Database));
        await using var db = new MySqlConnection(options.GetConnectionString());
        await db.OpenAsync();
        await using var identity = new MySqlCommand("SELECT @@server_uuid FROM (SELECT COUNT(*) FROM eg_load_sandbox) marker", db);
        Assert.AreEqual(uuid, Guid.Parse((string)(await identity.ExecuteScalarAsync())!));
        Assert.IsInstanceOfType<PointDataService>(app.Services.GetRequiredService<IPointDataService>());
        app.MapEnergyGateApi();
        app.Urls.Add("http://127.0.0.1:0");
        await app.StartAsync();
        using var http = new HttpClient(new HttpClientHandler { UseProxy = false }) { BaseAddress = new Uri(app.Urls.Single()) };
        IDataGateway[] clients = [app.Services.GetRequiredService<IDataGateway>(), new HttpDataGateway(http)];
        var period = new ReportPeriod(new DateTime(2026, 12, 10), ArchivePeriod.FirstDecade);
        int[] ids = [257, 258, 275, 276];
        // Для воспроизведения гонки обе стороны должны начать с отсутствующих записей.
        await using var initial = new MySqlCommand("""
            SELECT (SELECT COUNT(*) FROM energy WHERE device_id IN (257,258) AND inquiry_datetimestamp=@end)
                 + (SELECT COUNT(*) FROM power WHERE device_id IN (275,276) AND datetimestamp=@power AND pi=60)
            """, db);
        initial.Parameters.AddWithValue("@end", period.GetInputDates().End);
        initial.Parameters.AddWithValue("@power", period.GetInputDates().Power);
        Assert.AreEqual(0, Convert.ToInt32(await initial.ExecuteScalarAsync()), "Для теста нужна свежая копия.");

        async Task<double?[]> Calculate(int client)
        {
            var run = await SteampowerCalculationWorkflowService.MonitorAsync(
                client == 0 ? app.Services.GetRequiredService<ISteampowerCalculationWorkflowService>() : (ISteampowerCalculationWorkflowService)clients[client],
                period, false, CalculationStructureChoice.CurrentTree, _ => { });
            var nodes = run!.Workspace;
            var balance = nodes.FirstOrDefault(node => node.DocId == DocumentType.BalanceTotal && node.ParentId == 0)?.TotalValue;
            return ids.Select(id => nodes.Single(n => n.Id == id)).Select(n => n.Data == DataType.Power ? n.Ap1 : n.Ap2)
                .Append(balance).ToArray();
        }
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        int active = 0, overlap = 0, writes = 0, runs = 0;
        var tasks = Enumerable.Range(0, 12).Select(async worker =>
        {
            await start.Task;
            if (worker < 4)
            {
                for (var i = 0; i < 3; i++)
                {
                    Interlocked.Increment(ref active);
                    try { await Calculate(worker % 2); Interlocked.Increment(ref runs); }
                    finally { Interlocked.Decrement(ref active); }
                }
                return;
            }
            var id = ids[(worker - 4) / 2];
            for (int i = 0; i < 12; i++)
            {
                var power = id >= 275;
                await clients[worker % 2].SaveInputAsync(id, power ? period.GetInputDates().Power : period.GetInputDates().End,
                    300000 + worker * 100 + i, power ? DataType.Power : DataType.Energy);
                Interlocked.Increment(ref writes);
                if (Volatile.Read(ref active) > 0) Interlocked.Increment(ref overlap);
            }
        }).ToArray();
        start.SetResult();
        await Task.WhenAll(tasks);
        Console.WriteLine($"LOAD writes={writes} runs={runs} overlap={overlap} ms={clock.ElapsedMilliseconds}");
        Assert.IsTrue(overlap > 0);
        using var cache = new Microsoft.Data.Sqlite.SqliteConnection(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EnergyGate", "meter-data.sqlite"),
            Mode = Microsoft.Data.Sqlite.SqliteOpenMode.ReadOnly
        }.ToString());
        cache.Open();
        var expected = new List<double?>();
        foreach (var id in ids)
        {
            var power = id >= 275;
            var date = power ? period.GetInputDates().Power : period.GetInputDates().End;
            await using var check = new MySqlCommand(power
                ? "SELECT ap FROM power WHERE device_id=@id AND datetimestamp=@date"
                : "SELECT ap FROM energy WHERE device_id=@id AND inquiry_datetimestamp=@date", db);
            check.Parameters.AddWithValue("@id", id);
            check.Parameters.AddWithValue("@date", date);
            await using var rows = await check.ExecuteReaderAsync();
            Assert.IsTrue(await rows.ReadAsync());
            var actual = rows.GetDouble(0);
            Assert.IsFalse(await rows.ReadAsync());
            expected.Add(actual);
            using var q = cache.CreateCommand();
            var table = power ? "power_hourly" : "energy_daily";
            q.CommandText = $"SELECT payload FROM {table} WHERE source='127.0.0.1:3319/askpe' AND month=$month AND meter=$id";
            q.Parameters.AddWithValue("$month", new DateTime(2026,12,1).Ticks);
            q.Parameters.AddWithValue("$id", id);
            using var json = System.Text.Json.JsonDocument.Parse((byte[])q.ExecuteScalar()!);
            var cached = json.RootElement.EnumerateArray().Single(r => r.GetProperty("Date").GetDateTime() == date);
            Assert.AreEqual(cached.GetProperty("Ap").GetDouble(), actual);
            Console.WriteLine($"LOAD {id} DB=cache={actual}");
        }
        var final = await Task.WhenAll(Calculate(0), Calculate(1));
        CollectionAssert.AreEqual(expected.ToArray(), final[0].Take(ids.Length).ToArray());
        CollectionAssert.AreEqual(final[0], final[1]);
        Console.WriteLine($"LOAD Direct=WebAPI balance={final[0].Last()}");
        await using var blocker = new MySqlCommand(
            "SELECT GET_LOCK(SHA2('EnergyGate:askpe:UpdatePower:275:20261201000000',256),0)", db);
        Assert.AreEqual(1, Convert.ToInt32(await blocker.ExecuteScalarAsync()));
        try
        {
            await Assert.ThrowsExactlyAsync<TimeoutException>(() =>
                clients[0].SaveInputAsync(275, period.GetInputDates().Power, 999999, DataType.Power));
            await using var verify = new MySqlCommand(
                "SELECT ap FROM power WHERE device_id=275 AND datetimestamp=@date AND pi=60", db);
            verify.Parameters.AddWithValue("@date", period.GetInputDates().Power);
            Assert.AreEqual(expected[2], Convert.ToDouble(await verify.ExecuteScalarAsync()));
        }
        finally
        {
            blocker.CommandText = "SELECT RELEASE_LOCK(SHA2('EnergyGate:askpe:UpdatePower:275:20261201000000',256))";
            await blocker.ExecuteScalarAsync();
        }
    }
}
