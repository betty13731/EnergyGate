using EnergyGate.Clients.Common.Abstractions.Interfaces.Steampower;
using EnergyGate.Clients.Common.HostBuilderExtensions.Steampower;
using EnergyGate.Clients.Common.Services;
using EnergyGate.Clients.Common.Services.Steampower;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Extensions;
using EnergyGate.Core.BusinessLogic.Steampower;
using EnergyGate.Core.DataAccess.Context;
using EnergyGate.WebApi;
using Microsoft.AspNetCore.Builder;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Data.Common;
using System.Net;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class SteampowerReadApiTests
{
    [TestMethod]
    public async Task Reads_RoundTripDailyValuesAuditsAndWorkspaceWithoutCreatingArchive()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var factory = new PooledDbContextFactory<ArchivesContext>(
            new DbContextOptionsBuilder<ArchivesContext>().UseSqlite(connection).Options);
        await using var db = await factory.CreateDbContextAsync();
        await db.Database.EnsureCreatedAsync();
        var builder = WebApplication.CreateBuilder();
        var data = new ReadServices();
        builder.Services.AddSingleton<ISteampowerDailyMeasurementService>(data);
        builder.Services.AddSingleton<ISteampowerCalculationAuditService>(data);
        builder.Services.AddSingleton<ISteampowerWorkspaceService>(data);
        builder.Services.AddEnergyGateCoreServices(builder.Configuration);
        builder.Services.AddSingleton<IDbContextFactory<ArchivesContext>>(factory);
        await using var app = builder.Build();
        app.MapEnergyGateApi();
        app.Urls.Add("http://127.0.0.1:0");
        await app.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        var gateway = new HttpDataGateway(client);
        var service = new ClientService(gateway, gateway);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DeviceData:Mode"] = nameof(DeviceDataMode.Direct),
            ["AppOptions:Development"] = "true"
        }).Build();
        var services = new ServiceCollection();
        services.AddSteampowerClientServices(configuration);
        services.AddSingleton<IDbContextFactory<ArchivesContext>>(factory);
        services.AddSingleton<ISteampowerDailyMeasurementService>(data);
        services.AddSingleton<ISteampowerCalculationAuditService>(data);
        services.AddSingleton<ISteampowerWorkspaceService>(data);
        await using var provider = services.BuildServiceProvider();
        var directClient = provider.GetRequiredService<IClientService>();
        var period = new ReportPeriod(new DateTime(2024, 2, 29), ArchivePeriod.Monthly);

        Assert.IsFalse(await service.ArchiveExistsAsync(period));
        var result = await service.LoadWorkspaceDataAsync(period, forceReload: true, structureChoice: CalculationStructureChoice.CurrentTree);
        Assert.AreEqual(10, result.Workspace.Single().Id);
        Assert.AreEqual(20, result.Templates.Single().Id);
        Assert.AreEqual((period, true, false, CalculationStructureChoice.CurrentTree), data.WorkspaceRequest);
        var directWorkspace = await directClient.LoadWorkspaceDataAsync(period, forceReload: true, structureChoice: CalculationStructureChoice.CurrentTree);
        Assert.AreEqual(directWorkspace.Workspace.Single().Id, result.Workspace.Single().Id);
        Assert.AreEqual(directWorkspace.Templates.Single().Id, result.Templates.Single().Id);
        Assert.AreEqual(0, await db.Archs.CountAsync());
        var archive = app.Services.GetRequiredService<IArchiveDataService>();
        await archive.SaveArchiveSnapshotAsync(period.Choice, period.Date,
            [new() { Id = 10, Name = "Группа", Type = ObjectType.Group }]);
        Assert.IsTrue(await directClient.ArchiveExistsAsync(period));
        Assert.IsTrue(await service.ArchiveExistsAsync(period));

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => service.LoadWorkspaceDataAsync(period, saveNewArchive: true));
        var daily = await service.LoadDailyMeasurementsAsync(period, forceReload: true);
        Assert.IsTrue(data.ReloadDaily);
        var expected = await directClient.LoadDailyMeasurementsAsync(period);
        Assert.IsFalse(data.ReloadDaily);
        Assert.AreEqual(10d, daily[0].MeterConsumption);
        Assert.AreEqual(8d, daily[0].ArchiveProfile);
        Assert.AreEqual(expected[0].MeterConsumption, daily[0].MeterConsumption);
        Assert.AreEqual(expected[0].ArchiveProfile, daily[0].ArchiveProfile);
        Assert.AreEqual(expected[0].PeriodTotal, daily[0].PeriodTotal);
        Assert.AreEqual(period.Date, daily[0].Date);
        Assert.IsNull(daily[1].MeterConsumption);
        Assert.IsNull(daily[1].ArchiveProfile);

        var report = await service.AuditArchiveCalculationAsync(period, forceReload: true);
        Assert.IsTrue(data.ReloadAudit);
        var direct = await directClient.AuditArchiveCalculationAsync(period);
        Assert.IsFalse(data.ReloadAudit);
        Assert.AreEqual("server/report.md", direct.ReportPath);
        Assert.AreEqual(direct.Rows.Single(), report.Rows.Single());
        Assert.AreEqual(direct.Process.Single(), report.Process.Single());
        Assert.IsNull(report.ReportPath);
        var points = await service.AuditArchivePointStateAsync(period);
        Assert.AreEqual(report.PointStateChanges!.Single(), points.Rows.Single());
        Assert.AreEqual((await directClient.AuditArchivePointStateAsync(period)).Rows.Single(), points.Rows.Single());
        Assert.AreEqual(DateTimeKind.Utc, points.CheckedAtUtc.Kind);

        var invalid = await Assert.ThrowsExactlyAsync<HttpRequestException>(() =>
            service.LoadDailyMeasurementsAsync(period with { Choice = ArchivePeriod.SecondDecade }));
        Assert.AreEqual(HttpStatusCode.BadRequest, invalid.StatusCode);
        var badChoice = await Assert.ThrowsExactlyAsync<HttpRequestException>(() =>
            service.LoadWorkspaceDataAsync(period, structureChoice: (CalculationStructureChoice)999));
        Assert.AreEqual(HttpStatusCode.BadRequest, badChoice.StatusCode);
        data.Fail = true;
        var failure = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => service.AuditArchivePointStateAsync(period));
        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, failure.StatusCode);
        Assert.AreEqual(3, data.PointRequests);
    }

    private class ReadServices : ISteampowerDailyMeasurementService, ISteampowerCalculationAuditService, ISteampowerWorkspaceService
    {
        public (ReportPeriod, bool, bool, CalculationStructureChoice) WorkspaceRequest;
        public bool ReloadDaily;
        public bool ReloadAudit;
        public bool Fail;
        public int PointRequests;
        private readonly PointStateAuditRow change = new(10, "Точка", "Klf", "1", "2", true);

        public Task<IReadOnlyList<DailyMeasurementDto>> LoadDailyMeasurementsAsync(ReportPeriod period, CancellationToken cancellationToken = default, bool forceReload = false)
        {
            ReloadDaily = forceReload;
            return Task.FromResult<IReadOnlyList<DailyMeasurementDto>>([
                new() { DeviceId = 10, Date = period.Date, Data = DataType.Power, StartValue = 2, EndValue = 12, PowerValue = 8, PeriodTotal = 114 },
                new() { DeviceId = 11, Date = period.Date, Data = DataType.Energy, EndValue = 20 }
            ]);
        }

        public Task<CalculationAuditReport> AuditArchiveCalculationAsync(ReportPeriod period, CancellationToken cancellationToken = default, bool forceReload = false)
        {
            ReloadAudit = forceReload;
            return Task.FromResult(new CalculationAuditReport(period.Date, period.Choice.ToString(), true, ["Проверка"],
                [new(10, "Точка", "Points", "Accounting", 10, 11, 1)], "server/report.md", [change]));
        }

        public Task<PointStateAuditReport> AuditArchivePointStateAsync(ReportPeriod period, CancellationToken cancellationToken)
        {
            PointRequests++;
            if (Fail) throw new DatabaseException();
            return Task.FromResult(new PointStateAuditReport(period.Date, period.Choice.ToString(), true, [change], DateTime.UtcNow));
        }

        public Task<(IReadOnlyList<MeasurementNodeDto> Workspace, IReadOnlyList<MeasurementNodeDto> Templates)> LoadWorkspaceDataAsync(
            ReportPeriod period, CancellationToken cancellationToken, bool forceReload, bool saveNewArchive, CalculationStructureChoice structureChoice)
        {
            WorkspaceRequest = (period, forceReload, saveNewArchive, structureChoice);
            return Task.FromResult<(IReadOnlyList<MeasurementNodeDto>, IReadOnlyList<MeasurementNodeDto>)>(
                ([new() { Id = 10 }], [new() { Id = 20 }]));
        }

        public Task<IReadOnlyList<DailyMeasurementDto>> LoadDailyMeasurementsFromSnapshotAsync(SteampowerCalculationRunSnapshot snapshot, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<CalculationAuditReport> AuditArchiveCalculationFromSnapshotAsync(SteampowerCalculationRunSnapshot snapshot, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<(IReadOnlyList<MeasurementNodeDto> Workspace, IReadOnlyList<MeasurementNodeDto> Templates)> LoadWorkspaceDataFromSnapshotAsync(
            SteampowerCalculationRunSnapshot snapshot, bool saveNewArchive, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private class DatabaseException : DbException { }
}
