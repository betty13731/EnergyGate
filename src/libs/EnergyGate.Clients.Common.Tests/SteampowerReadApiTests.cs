using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Steampower;
using EnergyGate.WebApi;
using Microsoft.AspNetCore.Builder;
using System.Net;
using System.Net.Http.Json;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class SteampowerReadApiTests
{
    [TestMethod]
    public async Task RemovedReadsAreUnavailable_WhileWorkflowPrecheckValidatesPeriod()
    {
        var builder = DevelopmentTestApi.CreateBuilder();
        await using var app = builder.Build();
        app.MapEnergyGateApi();
        app.Urls.Add("http://127.0.0.1:0");
        await app.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        const string query = "?date=2024-02-29&choice=Monthly";
        foreach (var path in new[] { "archive/exists", "workspace", "daily-measurements", "archive/audit/calculation" })
        {
            using var response = await client.GetAsync("api/steampower/" + path + query);
            Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode, path);
        }
        using (var response = await client.DeleteAsync("api/steampower/archive/data" + query))
            Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
        var future = new ReportPeriod(new DateTime(DateTime.Today.Year + 1, 1, 20), ArchivePeriod.SecondDecade);
        using var precheck = await client.PostAsJsonAsync("api/steampower/archive/precheck", future);
        Assert.AreEqual(HttpStatusCode.BadRequest, precheck.StatusCode);
    }
}
