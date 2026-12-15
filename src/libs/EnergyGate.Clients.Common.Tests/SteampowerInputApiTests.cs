using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Services;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Extensions;
using EnergyGate.WebApi;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using System.Data.Common;
using System.Net;
using System.Net.Http.Json;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class SteampowerInputApiTests
{
    [TestMethod]
    public async Task SaveInput_ValidatesBeforeWritingAndWaitsForCompletion()
    {
        var builder = WebApplication.CreateBuilder();
        var input = new InputService();
        builder.Services.AddSingleton<ISteampowerInputService>(input);
        builder.Services.AddEnergyGateCoreServices(builder.Configuration);
        await using var app = builder.Build();
        app.MapEnergyGateApi();
        app.Urls.Add("http://127.0.0.1:0");
        await app.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        IDataGateway gateway = new HttpDataGateway(client);
        var date = new DateTime(2026, 12, 11);
        foreach (var (id, day, data) in new[] { (0, date, DataType.Power), (12, date.AddDays(1), DataType.Power), (12, date, DataType.None) })
        {
            var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => gateway.SaveInputAsync(id, day, 1, data));
            Assert.AreEqual(HttpStatusCode.BadRequest, error.StatusCode);
        }
        using var missing = await client.PostAsJsonAsync("api/steampower/inputs", new { id = 12, date, data = DataType.Power });
        Assert.AreEqual(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.AreEqual(0, input.Calls);

        var save = gateway.SaveInputAsync(12, date, 0, DataType.Energy);
        await input.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.IsFalse(save.IsCompleted);
        input.Committed.SetResult();
        await save;
        Assert.AreEqual((12, date, 0d, DataType.Energy), input.Last);

        var failure = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => gateway.SaveInputAsync(12, date, 2, DataType.Power));
        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, failure.StatusCode);
        Assert.AreEqual(2, input.Calls);
    }

    private class InputService : ISteampowerInputService
    {
        public int Calls;
        public (int, DateTime, double, DataType) Last;
        public TaskCompletionSource Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Committed = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task SaveInputAsync(int id, DateTime date, double value, DataType data, CancellationToken cancellationToken = default)
        {
            Last = (id, date, value, data);
            if (++Calls > 1) throw new DatabaseException();
            Started.TrySetResult();
            return Committed.Task.WaitAsync(cancellationToken);
        }
    }

    private class DatabaseException : DbException { }
}
