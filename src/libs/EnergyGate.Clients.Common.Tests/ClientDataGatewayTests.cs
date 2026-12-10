using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.HostBuilderExtensions;
using EnergyGate.Clients.Common.HostBuilderExtensions.Steampower;
using EnergyGate.Clients.Common.Services;
using EnergyGate.Common.Enums;
using EnergyGate.Common.Options;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Extensions;
using EnergyGate.Core.DataAccess.Context;
using EnergyGate.DeviceFactory.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class ClientDataGatewayTests
{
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
    public async Task WebApiMode_RegistersUnifiedGatewayStubWithoutDbContexts()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DeviceData:Mode"] = nameof(DeviceDataMode.WebApi)
            })
            .Build();
        var services = new ServiceCollection();
        AddServicesHostBuilderExtensions.ConfigureClientDataGateway(services, configuration);
        using var provider = services.BuildServiceProvider();

        var gateway = provider.GetRequiredService<IDataGateway>();

        Assert.IsInstanceOfType<WebApiDataGatewayStub>(gateway);
        Assert.IsTrue(ReferenceEquals(gateway, gateway.DeviceData));
        Assert.IsTrue(ReferenceEquals(gateway, provider.GetRequiredService<IDeviceDataGateway>()));
        Assert.IsNull(provider.GetService<IDbContextFactory<DevicesContext>>());
        await Assert.ThrowsExactlyAsync<NotSupportedException>(
            () => gateway.CheckDatabaseAvailabilityAsync(DatabaseAvailabilityScope.Primary));
        Assert.ThrowsExactly<NotSupportedException>(() => _ = gateway.Steampower);
        await Assert.ThrowsExactlyAsync<NotSupportedException>(
            () => gateway.DeviceData.GetPortsAsync());
    }

    [TestMethod]
    public void DirectMode_RegistersOneUnifiedGatewayImplementation()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DeviceData:Mode"] = nameof(DeviceDataMode.Direct)
            })
            .Build();
        var services = new ServiceCollection();

        AddServicesHostBuilderExtensions.ConfigureClientDataGateway(services, configuration);

        var gatewayRegistration = services.Single(descriptor => descriptor.ServiceType == typeof(IDataGateway));
        var deviceGatewayRegistration = services.Single(descriptor => descriptor.ServiceType == typeof(IDeviceDataGateway));
        Assert.AreEqual(typeof(DirectDataGateway), gatewayRegistration.ImplementationType);
        Assert.AreEqual(typeof(DirectDeviceDataGateway), deviceGatewayRegistration.ImplementationType);
    }

    [TestMethod]
    public void GatewayRegistration_RejectsConflictingModes()
    {
        var directConfiguration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DeviceData:Mode"] = nameof(DeviceDataMode.Direct)
            })
            .Build();
        var webApiConfiguration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DeviceData:Mode"] = nameof(DeviceDataMode.WebApi)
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
                ["DeviceData:Mode"] = nameof(DeviceDataMode.WebApi)
            })
            .Build();
        var services = new ServiceCollection();

        services.AddSteampowerClientServices(configuration);
        using var provider = services.BuildServiceProvider();

        Assert.IsNull(provider.GetService<IDbContextFactory<DevicesContext>>());
        Assert.IsNull(provider.GetService<IDbContextFactory<ArchivesContext>>());
        Assert.IsInstanceOfType<WebApiDataGatewayStub>(provider.GetRequiredService<IDataGateway>());
        Assert.IsNull(provider.GetService<ISteampowerBusinessService>());
    }

    [TestMethod]
    public void SteampowerClient_DirectModeResolvesUnifiedGatewayAndBusinessServices()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DeviceData:Mode"] = nameof(DeviceDataMode.Direct),
                ["AppOptions:Development"] = "true"
            })
            .Build();
        var services = new ServiceCollection();
        services.AddSteampowerClientServices(configuration);
        using var provider = services.BuildServiceProvider();

        var gateway = provider.GetRequiredService<IDataGateway>();

        Assert.IsInstanceOfType<DirectDataGateway>(gateway);
        Assert.AreSame(provider.GetRequiredService<IDeviceDataGateway>(), gateway.DeviceData);
        Assert.AreSame(provider.GetRequiredService<ISteampowerBusinessService>(), gateway.Steampower);
    }

    [TestMethod]
    public void DeviceClient_DirectModeResolvesUnifiedGateway()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DeviceData:Mode"] = nameof(DeviceDataMode.Direct),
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
        Assert.IsFalse(serviceTypes.Contains(typeof(IDeviceDataGateway)));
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
