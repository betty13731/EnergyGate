using EnergyGate.Common.Options;
using EnergyGate.Core.BusinessLogic.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace EnergyGate.Clients.Common.Tests;

internal static class DevelopmentTestApi
{
    public static WebApplicationBuilder CreateBuilder(
        bool useLocalDocker = false,
        bool loadSandbox = false,
        string archiveDatabase = "askpe")
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
        // Never inherit MySQL endpoints from the host application's appsettings.
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection();
        builder.Configuration["AppOptions:Development"] = "true";
        foreach (var section in new[] { nameof(DbConnectionOptions), nameof(ArchiveDbOptions) })
        {
            var prefix = $"{section}:Development";
            builder.Configuration[$"{prefix}:Server"] = "127.0.0.1";
            builder.Configuration[$"{prefix}:Port"] = useLocalDocker ? (loadSandbox ? "3319" : "3307") : "1";
            builder.Configuration[$"{prefix}:Database"] = useLocalDocker
                ? section == nameof(ArchiveDbOptions) ? archiveDatabase : "askpe"
                : "energygate_test";
            builder.Configuration[$"{prefix}:User"] = useLocalDocker ? Environment.GetEnvironmentVariable("EG_DOCKER_USER") : "test";
            builder.Configuration[$"{prefix}:Password"] = useLocalDocker ? Environment.GetEnvironmentVariable("EG_DOCKER_PASSWORD") : "test";
        }
        builder.Services.AddEnergyGateCoreServices(builder.Configuration);
        return builder;
    }
}

[TestClass]
public class DevelopmentTestApiTests
{
    [TestMethod]
    public async Task TestServer_UsesOnlyLocalDevelopmentSettings()
    {
        await using var app = DevelopmentTestApi.CreateBuilder().Build();
        Assert.IsTrue(app.Environment.IsDevelopment());
        Assert.IsTrue(app.Services.GetRequiredService<IOptions<AppOptions>>().Value.Development == true);
        var main = app.Services.GetRequiredService<DbConnectionOptions>();
        var archive = app.Services.GetRequiredService<ArchiveDbOptions>();
        Assert.AreEqual(("127.0.0.1", 1), (main.Server, main.Port));
        Assert.AreEqual(("127.0.0.1", 1), (archive.Server, archive.Port));
    }
}
