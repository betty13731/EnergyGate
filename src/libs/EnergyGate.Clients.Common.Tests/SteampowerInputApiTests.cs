using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Services;
using EnergyGate.Common.Contracts.DevicePolling;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.DeviceFactory.Abstractions;
using EnergyGate.WebApi;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using EnergyGate.Core.DataAccess.Context;
using EnergyGate.Core.Domen.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class SteampowerInputApiTests
{
    [TestMethod]
    public async Task ManualReading_UsesPollingGatewayAndWaitsForWrite()
    {
        var builder = DevelopmentTestApi.CreateBuilder();
        var committed = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var points = new SteampowerInputServiceTests.RecordingPointDataService { Completion = committed.Task };
        await using var deviceConnection = new SqliteConnection("Data Source=:memory:;Foreign Keys=False");
        await deviceConnection.OpenAsync();
        var deviceFactory = new PooledDbContextFactory<DevicesContext>(
            new DbContextOptionsBuilder<DevicesContext>().UseSqlite(deviceConnection).Options);
        await using (var devices = await deviceFactory.CreateDbContextAsync())
        {
            await devices.Database.EnsureCreatedAsync();
            devices.AccPoints.AddRange(
                new AccPoint { Id = 12, Name = "Мощность", Data = DataType.Power, Auto = false },
                new AccPoint { Id = 13, Name = "Энергия", Data = DataType.Energy, Auto = false },
                new AccPoint { Id = 14, Name = "Автоматическая", Data = DataType.Power, Auto = true });
            await devices.SaveChangesAsync();
        }
        builder.Services.AddSingleton<IDbContextFactory<DevicesContext>>(deviceFactory);
        builder.Services.AddSingleton<IPointDataService>(points);
        await using var app = builder.Build();
        app.MapEnergyGateApi();
        app.Urls.Add("http://127.0.0.1:0");
        await app.StartAsync();
        Assert.AreSame(points, app.Services.GetRequiredService<IPointDataService>());
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        IDataGateway gateway = new HttpDataGateway(client);
        using var legacy = await client.PostAsJsonAsync("api/steampower/inputs", new { });
        Assert.AreEqual(HttpStatusCode.NotFound, legacy.StatusCode);
        var date = new DateTime(2026, 12, 11);
        var reading = DevicePollingResult.Create(DbCommandType.UpdatePower, ("@id", 12), ("@date", date), ("@data0", 1));
        var poll = DevicePollingResult.Create(DbCommandType.InsertInquiry, ("@date", date));
        var missingValue = DevicePollingResult.Create(DbCommandType.UpdatePower, ("@id", 12), ("@date", date));
        using var incomplete = await client.PostAsJsonAsync("api/device-polling/batches", DevicePollingBatch.Create([missingValue]));
        Assert.AreEqual(HttpStatusCode.BadRequest, incomplete.StatusCode);
        foreach (var other in new[] { reading, poll })
        {
            using var response = await client.PostAsJsonAsync("api/device-polling/batches", DevicePollingBatch.Create([reading, other]));
            Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
        }
        foreach (var (id, day) in new[] { (0, date), (12, date.AddDays(1)), (12, date.AddHours(1)) })
        {
            var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => gateway.SaveInputAsync(id, day, 1, DataType.Power));
            Assert.AreEqual(HttpStatusCode.BadRequest, error.StatusCode);
        }
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => gateway.SaveInputAsync(12, date, 1, DataType.None));
        Assert.IsNull(points.Command);
        foreach (var invalid in new[] { date, date.AddMinutes(-5), date.AddDays(1).AddMinutes(-4) })
        {
            var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => gateway.SaveInputAsync(13, invalid, 0, DataType.Energy));
            Assert.AreEqual(HttpStatusCode.BadRequest, error.StatusCode);
        }
        foreach (var (id, data, inputDate) in new[]
        {
            (14, DataType.Power, date),
            (12, DataType.Energy, date.AddMinutes(-4)),
            (99, DataType.Power, date)
        })
        {
            var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => gateway.SaveInputAsync(id, inputDate, 1, data));
            Assert.AreEqual(HttpStatusCode.BadRequest, error.StatusCode);
        }
        Assert.IsNull(points.Command);
        var save = gateway.SaveInputAsync(13, date.AddMinutes(-4), 0, DataType.Energy);
        await points.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.IsFalse(save.IsCompleted);
        committed.SetResult(1);
        await save;
        Assert.AreEqual(DbCommandType.UpdateEnergy, points.Command!.CommandType);
        points.Completion = Task.FromException<int>(new DatabaseException());
        var failure = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => gateway.SaveInputAsync(12, date, 2, DataType.Power));
        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, failure.StatusCode);

        points.Completion = Task.FromResult(1);
        IPollingDataGateway direct = new DirectPollingDataGateway(
            null!, points, app.Services.GetRequiredService<ISteampowerInputService>());
        await direct.SaveManualReadingAsync(12, date, 2, DataType.Power);
        Assert.AreEqual(DbCommandType.UpdatePower, points.Command.CommandType);
        var parameters = points.Command.Parameters!.Cast<DbParameter>().ToDictionary(p => p.ParameterName, p => p.Value);
        Assert.AreEqual(2d, parameters["@data0"]);
        Assert.AreEqual(date, parameters["@date"]);
        Assert.AreEqual(12, parameters["@id"]);
    }

    private class DatabaseException : DbException { }
}
