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
public class ArchiveReadBenchmarkTests
{
    [TestMethod, TestCategory("MySqlDocker")]
    public async Task ArchiveReadBenchmark()
    {
        if (Environment.GetEnvironmentVariable("EG_BENCH") != "1" ||
            !Guid.TryParse(Environment.GetEnvironmentVariable("EG_DOCKER_UUID"), out _))
            Assert.Inconclusive("Требуется явный запуск на MySQL Docker Development.");
        var builder = DevelopmentTestApi.CreateBuilder(useLocalDocker: true);
        builder.Configuration["Data:Mode"] = "Direct";
        AddServicesHostBuilderExtensions.ConfigureClientDataGateway(builder.Services, builder.Configuration);
        await using var app = builder.Build();
        Assert.IsTrue(app.Environment.IsDevelopment());
        var options = app.Services.GetRequiredService<DbConnectionOptions>();
        var archive = app.Services.GetRequiredService<ArchiveDbOptions>();
        Assert.AreEqual(("127.0.0.1", 3307, "askpe"), (options.Server, options.Port, options.Database));
        Assert.AreEqual((options.Server, options.Port, options.Database), (archive.Server, archive.Port, archive.Database));
        await using var db = new MySqlConnection(options.GetConnectionString());
        await db.OpenAsync();
        await using var identity = new MySqlCommand("SELECT @@server_uuid", db);
        Assert.AreEqual(Environment.GetEnvironmentVariable("EG_DOCKER_UUID"), (string)(await identity.ExecuteScalarAsync())!);
        Assert.IsInstanceOfType<PointDataService>(app.Services.GetRequiredService<IPointDataService>());
        app.MapEnergyGateApi();
        app.Urls.Add("http://127.0.0.1:0");
        await app.StartAsync();
        using var http = new HttpClient(new HttpClientHandler { UseProxy = false }) { BaseAddress = new Uri(app.Urls.Single()) };
        var api = new HttpDataGateway(http);
        var direct = app.Services.GetRequiredService<IDataGateway>();
        var workflow = app.Services.GetRequiredService<ISteampowerCalculationWorkflowService>();
        var period = new ReportPeriod(new DateTime(2026, 11, 30), ArchivePeriod.Monthly);
        var hashes = new Dictionary<string,string>();
        foreach (var mode in new[] { "Current", "Archived", "Stored" }.Where(m => Environment.GetEnvironmentVariable("EG_BENCH_MODE") is not { } filter || m == filter))
        for (int round = -1; round < 5; round++)
        foreach (var web in round % 2 == 0 ? new[] { true, false } : new[] { false, true })
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            object output;
            {
                var client = web ? (ISteampowerCalculationWorkflowService)api : workflow;
                Assert.IsTrue((await client.PrecheckPeriodAsync(period)).HasArchiveInDatabase);
                var result = await SteampowerCalculationWorkflowService.MonitorAsync(client, period, false,
                    mode switch { "Current" => CalculationStructureChoice.CurrentTree, "Archived" => CalculationStructureChoice.ArchivedTree, _ => CalculationStructureChoice.StoredArchive },
                    _ => { });
                Assert.IsNotNull(result);
                Assert.IsFalse(result.SaveNewArchive);
                output = new { result.Workspace, result.Templates, result.DailyMeasurements, result.Differences };
            }
            watch.Stop();
            var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(output)));
            hashes.TryAdd(mode, hash);
            if (round == -1)
                Console.WriteLine($"CONTROL {mode} {(web ? "Web" : "Direct")} {hash}");
            Assert.AreEqual(hashes[mode], hash, $"{mode} web={web}");
            if (round >= 0)
                Console.WriteLine($"BENCH {mode} {(web ? "Web" : "Direct")} {watch.ElapsedMilliseconds}");
        }
    }
}
