using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.HostBuilderExtensions;
using EnergyGate.Clients.Common.HostBuilderExtensions.Steampower;
using EnergyGate.Clients.Common.Services;
using EnergyGate.Common.Contracts.DevicePolling;
using EnergyGate.Common.Enums;
using EnergyGate.Common.Options;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Extensions;
using EnergyGate.Core.BusinessLogic.Steampower;
using EnergyGate.Core.DataAccess.Context;
using EnergyGate.Core.Domen.Entities;
using EnergyGate.DeviceFactory.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class ClientDataGatewayTests
{
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task Publish_LostResponseIsNotRetried(bool loseStartResponse)
    {
        var starts = 0;
        using var handler = new TestHttpHandler(request =>
        {
            if (request.Method == HttpMethod.Post)
            {
                starts++;
                StringAssert.Contains(request.RequestUri!.Query, "publish=true");
                if (!loseStartResponse)
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Accepted)
                    {
                        Content = JsonContent.Create(new { operationId = Guid.NewGuid() })
                    });
            }
            throw new HttpRequestException("Соединение разорвано");
        });
        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1/") };
        var period = new ReportPeriod(new DateTime(2026, 11, 30), ArchivePeriod.Monthly);
        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            new HttpDataGateway(client).RunAsync(period, true, CalculationStructureChoice.CurrentTree, _ => { }));
        StringAssert.Contains(exception.Message, "сохранение не подтверждено. Проверьте архив");
        Assert.AreEqual(1, starts);
        Assert.AreEqual(loseStartResponse ? 1 : 2, handler.RequestCount);
    }

    [TestMethod]
    [DataRow(true, 8088, null)]
    [DataRow(true, 8089, 8089)]
    [DataRow(false, 5080, 8089)]
    [DataRow(false, 5080, null)]
    public void WebApi_DefaultAddressDependsOnDevelopment(bool development, int port, int? developmentPort)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AppOptions:Development"] = development.ToString(),
            ["WebService:DevelopmentPort"] = developmentPort?.ToString(),
            ["Data:Mode"] = "WebApi"
        }).Build();
        var services = new ServiceCollection();
        AddServicesHostBuilderExtensions.ConfigureClientDataGateway(services, configuration);
        using var provider = services.BuildServiceProvider();
        Assert.AreEqual(new Uri($"http://127.0.0.1:{port}/"), provider.GetRequiredService<HttpClient>().BaseAddress);
    }

    [TestMethod]
    [DataRow("Steampower.Settings")]
    [DataRow("Steampower.Avalonia")]
    public async Task DevelopmentWebApi_StartsDockerBeforeReadingPorts(string settingsFolder)
    {
        if (Environment.GetEnvironmentVariable("EG_TEST_WEB_DOCKER") != "1")
            Assert.Inconclusive("Для запуска Docker задайте EG_TEST_WEB_DOCKER=1.");
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "EnergyGate.sln")))
            directory = directory.Parent;
        Assert.IsNotNull(directory);
        var configuration = new ConfigurationBuilder()
            .SetBasePath(Path.Combine(directory.FullName, "src", "apps", settingsFolder))
            .AddJsonFile("appsettings.json")
            .AddJsonFile("appsettings.Local.json", optional: true)
            .Build();
        Assert.IsTrue(configuration.GetValue<bool>("AppOptions:Development"));
        Assert.AreEqual("WebApi", configuration["Data:Mode"]);
        Assert.IsNull(configuration["WebService:BaseUrl"]);
        Assert.AreEqual(settingsFolder == "Steampower.Avalonia" ? "askpe1" : "askpe",
            configuration["ArchiveDbOptions:Development:Database"]);
        var services = new ServiceCollection();
        AddServicesHostBuilderExtensions.ConfigureClientDataGateway(services, configuration);
        using var provider = services.BuildServiceProvider();
        var gateway = provider.GetRequiredService<IDataGateway>();
        Assert.IsNotNull(await gateway.VirtualPorts.GetPortsWithCounterCountsAsync());
        Assert.IsTrue((await gateway.TreeSchema.GetAllAsync()).Count > 0);
    }

    [TestMethod]
    public async Task CheckDatabaseAvailability_PrimaryScopeChecksOnlyPrimaryDatabase()
    {
        var devicesFactory = new FailingDbContextFactory<DevicesContext>();
        var archivesFactory = new FailingDbContextFactory<ArchivesContext>();
        var gateway = CreateDirectGateway(devicesFactory, archivesFactory);

        var result = await gateway.CheckDatabaseAvailabilityAsync(DatabaseAvailabilityScope.Primary);

        Assert.AreEqual(1, result.Count);
        Assert.AreEqual("Основная БД", result[0].Name);
        Assert.AreEqual(1, devicesFactory.Calls);
        Assert.AreEqual(0, archivesFactory.Calls);
    }

    [TestMethod]
    public async Task CheckDatabaseAvailability_AllScopeChecksBothDatabases()
    {
        var devicesFactory = new FailingDbContextFactory<DevicesContext>();
        var archivesFactory = new FailingDbContextFactory<ArchivesContext>();
        var gateway = CreateDirectGateway(devicesFactory, archivesFactory);

        var result = await gateway.CheckDatabaseAvailabilityAsync(DatabaseAvailabilityScope.All);

        CollectionAssert.AreEqual(
            new[] { "Основная БД", "Архивная БД" },
            result.Select(database => database.Name).ToArray());
        Assert.AreEqual(1, devicesFactory.Calls);
        Assert.AreEqual(1, archivesFactory.Calls);
    }

    [TestMethod]
    public async Task CheckDatabaseAvailability_InvalidScopeDoesNotStartChecks()
    {
        var devicesFactory = new FailingDbContextFactory<DevicesContext>();
        var archivesFactory = new FailingDbContextFactory<ArchivesContext>();
        var gateway = CreateDirectGateway(devicesFactory, archivesFactory);

        await Assert.ThrowsExactlyAsync<ArgumentOutOfRangeException>(
            () => gateway.CheckDatabaseAvailabilityAsync((DatabaseAvailabilityScope)int.MaxValue));

        Assert.AreEqual(0, devicesFactory.Calls);
        Assert.AreEqual(0, archivesFactory.Calls);
    }

    [TestMethod]
    public void WebApiMode_RegistersUnifiedHttpGatewayWithoutDbContexts()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Data:Mode"] = nameof(DataMode.WebApi),
                ["WebService:BaseUrl"] = "https://localhost:5443/gateway",
                ["WebService:TimeoutSeconds"] = "12"
            })
            .Build();
        var services = new ServiceCollection();
        AddDbContextHostBuilderExtensions.ConfigureDbContext(services, configuration);
        AddServicesHostBuilderExtensions.ConfigureServices(services, configuration);
        using var provider = services.BuildServiceProvider();

        var gateway = provider.GetRequiredService<IDataGateway>();

        Assert.IsInstanceOfType<HttpDataGateway>(gateway);
        Assert.AreSame<object>(gateway, gateway.Data);
        Assert.AreSame<object>(gateway, provider.GetRequiredService<IPollingDataGateway>());
        Assert.IsNull(provider.GetService<IDbContextFactory<DevicesContext>>());
        Assert.IsNull(provider.GetService<IDbContextFactory<ArchivesContext>>());
        Assert.AreEqual(new Uri("https://localhost:5443/gateway/"), provider.GetRequiredService<HttpClient>().BaseAddress);
        Assert.AreEqual(TimeSpan.FromSeconds(12), provider.GetRequiredService<HttpClient>().Timeout);
        Assert.ThrowsExactly<NotSupportedException>(() => _ = gateway.Steampower);
    }

    [TestMethod]
    public async Task ManualInputs_SendSeparatePollingBatchesAndRequireMatchingAcknowledgement()
    {
        var ids = new HashSet<Guid>();
        var date = new DateTime(2026, 12, 11);
        using var handler = new TestHttpHandler(async request =>
        {
            Assert.AreEqual("/api/device-polling/batches", request.RequestUri!.AbsolutePath);
            var batch = (await request.Content!.ReadFromJsonAsync<DevicePollingBatch>())!;
            Assert.IsTrue(ids.Add(batch.BatchId));
            var result = batch.Results.Single();
            Assert.AreEqual(ids.Count == 1 ? DbCommandType.UpdateEnergy : DbCommandType.UpdatePower, result.CommandType);
            Assert.AreEqual(12, result.Parameters.GetProperty("@id").GetInt32());
            Assert.AreEqual(date, result.Parameters.GetProperty("@date").GetDateTime());
            Assert.AreEqual(73.25, result.Parameters.GetProperty("@data0").GetDouble());
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new DevicePollingBatchAcknowledgement(batch.BatchId, true, ids.Count == 1 ? 1 : 0))
            };
        });
        using var provider = CreateWebApiProvider(handler);
        var gateway = provider.GetRequiredService<IDataGateway>();
        await gateway.SaveInputAsync(12, date, 73.25, DataType.Energy);
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => gateway.SaveInputAsync(12, date, 73.25, DataType.Power));
        Assert.AreEqual(2, handler.RequestCount);
    }

    [TestMethod]
    public async Task WebApiMode_PostsPollingBatchAndReadsExistingAcknowledgement()
    {
        var batch = DevicePollingBatch.Create([DevicePollingResult.Create(DbCommandType.InsertInquiry, ("@date", DateTime.UnixEpoch))]);
        using var handler = new TestHttpHandler(async request =>
        {
            Assert.AreEqual(HttpMethod.Post, request.Method);
            Assert.AreEqual("/api/device-polling/batches", request.RequestUri!.AbsolutePath);
            using var json = await request.Content!.ReadFromJsonAsync<JsonDocument>();
            Assert.AreEqual("InsertInquiry", json!.RootElement.GetProperty("results")[0].GetProperty("commandType").GetString());
            var body = json.RootElement.Deserialize<DevicePollingBatch>();
            Assert.AreEqual(batch.BatchId, body!.BatchId);
            Assert.AreEqual(DbCommandType.InsertInquiry, body.Results.Single().CommandType);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { batchId = batch.BatchId, completed = true, processedCount = 1 })
            };
        });
        using var provider = CreateWebApiProvider(handler);

        var result = await provider.GetRequiredService<IPollingDataGateway>().SavePollingBatchAsync(batch);

        Assert.IsNull(result.EnsureMatches(batch));
        Assert.AreEqual(1, handler.RequestCount);
    }

    [TestMethod]
    [DataRow("5")]
    [DataRow("\"5\"")]
    [DataRow("\"InsertEnergy, InsertVoltage\"")]
    public void PollingBatch_RejectsCommandTypesOtherThanSingleNames(string commandType)
    {
        var json = $$$"""
            {"batchId":"4245e542-9976-4173-811d-f1b73c0ec342","results":[{"commandType":{{{commandType}}},"parameters":{}}]}
            """;

        Assert.ThrowsExactly<JsonException>(() => JsonSerializer.Deserialize<DevicePollingBatch>(json));
    }

    [TestMethod]
    public async Task WebApiMode_ShowsServerErrorWithoutResendingPollingBatch()
    {
        using var handler = new TestHttpHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
        {
            Content = JsonContent.Create(new { code = "polling_batch_failed", message = "Ошибка записи", traceId = "test-trace" })
        }));
        using var provider = CreateWebApiProvider(handler);

        var exception = await Assert.ThrowsExactlyAsync<HttpRequestException>(() =>
            provider.GetRequiredService<IPollingDataGateway>().SavePollingBatchAsync(DevicePollingBatch.Create([])));

        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, exception.StatusCode);
        StringAssert.Contains(exception.Message, "Ошибка записи");
        StringAssert.Contains(exception.Message, "test-trace");
        Assert.AreEqual(1, handler.RequestCount);
    }

    [TestMethod]
    public async Task WebApiMode_ReadsPollingConfigurationAndSendsOnlyPointDates()
    {
        const string configurationJson = """
            [{"id":4,"name":"Порт","netAddress":"127.0.0.1","coordinates":{"schematic":{"x":0.25,"y":0.5}},
              "location":"Цех","order":1,"family":"MOXA1","reqInterval":30,"alias":{"alias":"4001","alias1":"4800"},
              "api":{"user":"api-user","password":"api-password","port":"80","portNumber":"1"},"connect":"Tcp",
              "availableCounterCount":1,"unavailableCounterCount":0,"accPoints":[{"id":7,"name":"Счётчик","addr":123,
              "speed":9600,"parity":"Even","password":"123456","ktu":2,"kti":3,"k_use_db":true,"klf":1,"order":null,
              "cnst":1,"variantIspoln":0,"u1":true,"k":null,"data":"Energy","devTypeId":5,"auto":true,"isPoll":true,
              "active":true,"deviceDate":null,"logDate":null,"dev_cnst":null,"virtualPortId":4,"isHexPass":false,
              "devTypes":{"id":5,"name":"Mercury230"},"params":[{"id":1,"accPointId":7,"tagId":10}]}]}]
            """;
        using var handler = new TestHttpHandler(async request =>
        {
            if (request.Method == HttpMethod.Get)
            {
                Assert.AreEqual("/api/device-polling/configuration", request.RequestUri!.AbsolutePath);
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(configurationJson, Encoding.UTF8, "application/json")
                };
            }

            Assert.AreEqual(HttpMethod.Put, request.Method);
            Assert.AreEqual("/api/device-polling/point-dates", request.RequestUri!.AbsolutePath);
            using var body = await request.Content!.ReadFromJsonAsync<JsonDocument>();
            var update = body!.RootElement.EnumerateArray().Single();
            CollectionAssert.AreEquivalent(new[] { "accPointId", "deviceDate", "logDate" }, update.EnumerateObject().Select(item => item.Name).ToArray());
            Assert.AreEqual(7, update.GetProperty("accPointId").GetInt32());
            Assert.AreEqual(DateTime.UnixEpoch, update.GetProperty("logDate").GetDateTime());
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });
        using var provider = CreateWebApiProvider(handler);
        var gateway = provider.GetRequiredService<IPollingDataGateway>();

        var configuration = (await gateway.GetPortsAsync())!.Single();
        var device = configuration.AccPoints.Single();

        Assert.AreEqual(PortsFamily.MOXA1, configuration.Family);
        Assert.AreEqual(0.25, configuration.Coordinates!.Schematic!.X);
        Assert.AreEqual("api-user", configuration.Api!.User);
        Assert.AreEqual(DataType.Energy, device.Data);
        Assert.IsTrue(device.IsInstantValues);
        device.LogDate = DateTime.UnixEpoch;
        await gateway.UpdatePointsAsync([device]);
        Assert.AreEqual(2, handler.RequestCount);
    }

    [TestMethod]
    public void BusinessPortMapping_PreservesExistingWebApiShape()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddEnergyGateAutoMapper();
        using var provider = services.BuildServiceProvider();
        var mapper = provider.GetRequiredService<AutoMapper.IMapper>();
        var source = new VirtualPort
        {
            Id = 4,
            Family = PortsFamily.MOXA1,
            Connect = ConnectFamily.Tcp,
            AccPoints =
            [
                new AccPoint { Id = 7, Active = true, Data = DataType.Energy, Params = [new Param { Id = 1, tag_id = 10 }] },
                new AccPoint { Id = 8, Active = false }
            ]
        };
        var port = mapper.Map<VirtualPortDto>(source);
        var point = port.AccPoints.First();
        point.VirtualPorts = port;
        point.Params.Single().AccPoints = point;

        var response = JsonSerializer.SerializeToElement(port, JsonSerializerOptions.Web);
        var pointJson = response.GetProperty("accPoints")[0];
        var parameter = pointJson.GetProperty("params")[0];

        Assert.AreEqual("MOXA1", response.GetProperty("family").GetString());
        Assert.AreEqual("Tcp", response.GetProperty("connect").GetString());
        Assert.AreEqual(1, response.GetProperty("availableCounterCount").GetInt32());
        Assert.AreEqual(1, response.GetProperty("unavailableCounterCount").GetInt32());
        Assert.AreEqual("Energy", pointJson.GetProperty("data").GetString());
        Assert.AreEqual(10, parameter.GetProperty("tagId").GetInt32());
        CollectionAssert.AreEquivalent(new[] { "id", "accPointId", "tagId" }, parameter.EnumerateObject().Select(property => property.Name).ToArray());
        Assert.IsFalse(pointJson.TryGetProperty("virtualPorts", out _));
        Assert.IsFalse(pointJson.TryGetProperty("isInstantValues", out _));
    }

    private static ServiceProvider CreateWebApiProvider(HttpMessageHandler handler)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Data:Mode"] = nameof(DataMode.WebApi) })
            .Build();
        var services = new ServiceCollection();
        services.AddSingleton(_ => new HttpClient(handler, disposeHandler: false) { BaseAddress = new Uri("http://localhost/") });
        AddServicesHostBuilderExtensions.ConfigureClientDataGateway(services, configuration);
        return services.BuildServiceProvider();
    }

    private sealed class TestHttpHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        public int RequestCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestCount++;
            return respond(request);
        }
    }

    [TestMethod]
    public void DirectMode_RegistersOneUnifiedGatewayImplementation()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Data:Mode"] = nameof(DataMode.Direct)
            })
            .Build();
        var services = new ServiceCollection();

        AddServicesHostBuilderExtensions.ConfigureClientDataGateway(services, configuration);

        var gatewayRegistration = services.Single(descriptor => descriptor.ServiceType == typeof(IDataGateway));
        var deviceGatewayRegistration = services.Single(descriptor => descriptor.ServiceType == typeof(IPollingDataGateway));
        Assert.AreEqual(typeof(DirectDataGateway), gatewayRegistration.ImplementationType);
        Assert.AreEqual(typeof(DirectPollingDataGateway), deviceGatewayRegistration.ImplementationType);
    }

    [TestMethod]
    public void GatewayRegistration_RejectsConflictingModes()
    {
        var directConfiguration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Data:Mode"] = nameof(DataMode.Direct)
            })
            .Build();
        var webApiConfiguration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Data:Mode"] = nameof(DataMode.WebApi)
            })
            .Build();
        var services = new ServiceCollection();
        AddServicesHostBuilderExtensions.ConfigureClientDataGateway(services, directConfiguration);

        Assert.ThrowsExactly<InvalidOperationException>(
            () => AddServicesHostBuilderExtensions.ConfigureClientDataGateway(services, webApiConfiguration));
    }

    [TestMethod]
    public void SteampowerClient_WebApiModeDoesNotRegisterDbContextFactories()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Data:Mode"] = nameof(DataMode.WebApi)
            })
            .Build();
        var services = new ServiceCollection();

        services.AddSteampowerClientServices(configuration);
        using var provider = services.BuildServiceProvider();

        Assert.IsNull(provider.GetService<IDbContextFactory<DevicesContext>>());
        Assert.IsNull(provider.GetService<IDbContextFactory<ArchivesContext>>());
        Assert.IsInstanceOfType<HttpDataGateway>(provider.GetRequiredService<IDataGateway>());
        Assert.IsNull(provider.GetService<ISteampowerBusinessService>());
    }

    [TestMethod]
    public void SteampowerClient_DirectModeResolvesUnifiedGatewayAndBusinessServices()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Data:Mode"] = nameof(DataMode.Direct),
                ["AppOptions:Development"] = "true"
            })
            .Build();
        var services = new ServiceCollection();
        services.AddSteampowerClientServices(configuration);
        using var provider = services.BuildServiceProvider();

        var gateway = provider.GetRequiredService<IDataGateway>();

        Assert.IsInstanceOfType<DirectDataGateway>(gateway);
        Assert.AreSame(provider.GetRequiredService<IPollingDataGateway>(), gateway.Data);
        Assert.AreSame(provider.GetRequiredService<ISteampowerBusinessService>(), gateway.Steampower);
    }

    [TestMethod]
    public void DeviceClient_DirectModeResolvesUnifiedGateway()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Data:Mode"] = nameof(DataMode.Direct),
                ["AppOptions:Development"] = "true"
            })
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();
        AddDbContextHostBuilderExtensions.ConfigureDbContext(services, configuration);
        AddAutoMapperHostBuilderExtensions.ConfigureMapper(services);
        AddServicesHostBuilderExtensions.ConfigureServices(services, configuration);
        using var provider = services.BuildServiceProvider();

        Assert.IsInstanceOfType<DirectDataGateway>(provider.GetRequiredService<IDataGateway>());
    }

    [TestMethod]
    public void AddEnergyGateCoreServices_RegistersBackendServicesWithoutClientOrPollingServices()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AppOptions:Development"] = "true",
                ["DbConnectionOptions:Development:Server"] = "localhost",
                ["DbConnectionOptions:Development:User"] = "test",
                ["DbConnectionOptions:Development:Password"] = "test",
                ["DbConnectionOptions:Development:Database"] = "energygate",
                ["ArchiveDbOptions:Development:Server"] = "localhost",
                ["ArchiveDbOptions:Development:User"] = "test",
                ["ArchiveDbOptions:Development:Password"] = "test",
                ["ArchiveDbOptions:Development:Database"] = "energygate"
            })
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();

        services.AddEnergyGateCoreServices(configuration);

        var serviceTypes = services.Select(descriptor => descriptor.ServiceType).ToHashSet();
        Assert.IsTrue(serviceTypes.Contains(typeof(IVirtualPortService)));
        Assert.IsTrue(serviceTypes.Contains(typeof(IPointDataService)));
        Assert.IsTrue(serviceTypes.Contains(typeof(IArchiveDataService)));
        Assert.IsTrue(serviceTypes.Contains(typeof(ISteampowerBusinessService)));
        Assert.IsFalse(serviceTypes.Contains(typeof(IDataGateway)));
        Assert.IsFalse(serviceTypes.Contains(typeof(IPollingDataGateway)));
        Assert.IsFalse(serviceTypes.Contains(typeof(IPollService)));
        Assert.IsFalse(serviceTypes.Any(type => type.Assembly == typeof(IDataGateway).Assembly));
        Assert.IsFalse(serviceTypes.Any(type => type.Assembly == typeof(IPollService).Assembly));
    }

    private static DirectDataGateway CreateDirectGateway(
        FailingDbContextFactory<DevicesContext> devicesFactory,
        FailingDbContextFactory<ArchivesContext> archivesFactory) =>
        new(
            null!,
            null!,
            null!,
            null!,
            devicesFactory,
            archivesFactory,
            new DbConnectionOptions { Server = string.Empty },
            new ArchiveDbOptions { Server = string.Empty },
            NullLogger<DirectDataGateway>.Instance);

    private sealed class FailingDbContextFactory<TContext> : IDbContextFactory<TContext>
        where TContext : DbContext
    {
        public int Calls { get; private set; }

        public TContext CreateDbContext() => throw new NotSupportedException();

        public Task<TContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromException<TContext>(new NotSupportedException("No database connection in this test."));
        }
    }
}
