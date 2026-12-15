using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Services;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class SteampowerDailyMeasurementServiceTests
{
    [TestMethod]
    public async Task LoadDailyMeasurements_UsesLeapMonthStartAndExclusiveEnd()
    {
        var devices = new[] { Device(1, DataType.Power), Device(2, DataType.Energy) };
        var pointData = new RecordingPointDataService();
        var service = CreateService(devices, pointData);
        var period = new ReportPeriod(new DateTime(2024, 2, 29), ArchivePeriod.Monthly);

        await service.LoadDailyMeasurementsAsync(period, forceReload: true);

        Assert.AreEqual(new DateTime(2024, 2, 1), pointData.PowerQuery!.Value.From);
        Assert.AreEqual(new DateTime(2024, 3, 1), pointData.PowerQuery.Value.ToExclusive);
        Assert.AreEqual(new DateTime(2024, 2, 1), pointData.EnergyQuery!.Value.From);
        Assert.AreEqual(new DateTime(2024, 3, 1), pointData.EnergyQuery.Value.ToExclusive);
        Assert.AreEqual(new DateTime(2024, 2, 1), pointData.PreviousEnergyQuery!.Value.BeforeExclusive);
    }

    [TestMethod]
    public async Task LoadDailyMeasurements_EmptyReadingsReturnNoRows()
    {
        var devices = new[] { Device(1, DataType.Power), Device(2, DataType.Energy) };
        var service = CreateService(devices, new RecordingPointDataService());

        var result = await service.LoadDailyMeasurementsAsync(
            new ReportPeriod(new DateTime(2026, 2, 10), ArchivePeriod.FirstDecade),
            forceReload: true);

        Assert.AreEqual(0, result.Count);
    }

    [TestMethod]
    public async Task LoadDailyMeasurements_AveragesPowerDuplicatesByHourAndOmitsEnergyWithoutStartReading()
    {
        var powerDevice = Device(1, DataType.Power);
        var energyDevice = Device(2, DataType.Energy);
        var pointData = new RecordingPointDataService
        {
            PowerReadings =
            [
                new(powerDevice.Point.Id, new DateTime(2026, 2, 10, 8, 0, 0), 10),
                new(powerDevice.Point.Id, new DateTime(2026, 2, 10, 8, 30, 0), 14),
                new(powerDevice.Point.Id, new DateTime(2026, 2, 10, 9, 0, 0), 3),
                new(powerDevice.Point.Id, new DateTime(2026, 2, 10, 9, 45, 0), 9)
            ],
            EnergyReadings = [new(energyDevice.Point.Id, new DateTime(2026, 2, 10, 12, 0, 0), 500)]
        };
        var service = CreateService([powerDevice, energyDevice], pointData);

        var result = await service.LoadDailyMeasurementsAsync(
            new ReportPeriod(new DateTime(2026, 2, 10), ArchivePeriod.FirstDecade),
            forceReload: true);

        var powerRow = result.Single();
        Assert.AreEqual(powerDevice.Point.Id, powerRow.DeviceId);
        Assert.AreEqual(new DateTime(2026, 2, 10), powerRow.Date);
        Assert.AreEqual(18d, powerRow.PowerValue);
        Assert.IsNull(powerRow.StartValue);
        Assert.IsNull(powerRow.EndValue);
    }

    private static SteampowerDailyMeasurementService CreateService(
        IReadOnlyList<SteampowerDevicePoint> devices,
        RecordingPointDataService pointData) =>
        new(new RecordingWorkspaceDataService(devices), pointData, new EmptyCalculationCache());

    private static SteampowerDevicePoint Device(int id, DataType data) => new(
        new AccPointDto { Id = id, Name = $"Device {id}", Data = data, Klf = 1 },
        $"COM{id}",
        id);

    private sealed class RecordingWorkspaceDataService(IReadOnlyList<SteampowerDevicePoint> devices) : ISteampowerWorkspaceDataService
    {
        public Task<SteampowerCalculationRunSnapshot> CreateCalculationRunSnapshotAsync(
            ReportPeriod period,
            CalculationStructureChoice structureChoice,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task LoadCurrentCalculationRunDataAsync(
            SteampowerCalculationRunSnapshot snapshot,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<SteampowerDevicePoint>> LoadDevicePointsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(devices);

        public Task<List<MeasurementNodeDto>> LoadCurrentTreeAsync(CancellationToken cancellationToken, bool templatesOnly = false) =>
            throw new NotSupportedException();

        public Task<List<MeasurementNodeDto>> LoadArchivedTreeAsync(ReportPeriod period, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public void LoadCurrentPointDataFromSnapshot(
            List<MeasurementNodeDto> nodes,
            ReportPeriod period,
            SteampowerCalculationRunSnapshot snapshot) => throw new NotSupportedException();

        public void LoadDeviceMetadata(IEnumerable<SteampowerDevicePoint> points, List<MeasurementNodeDto> nodes) =>
            throw new NotSupportedException();

        public void ApplyCurrentDeviceMetadataToArchivedNodes(IEnumerable<SteampowerDevicePoint> points, IEnumerable<MeasurementNodeDto> nodes) =>
            throw new NotSupportedException();

        public void ApplyCurrentPointNamesToArchivedTemplates(IEnumerable<SteampowerDevicePoint> points, IEnumerable<MeasurementNodeDto> nodes) =>
            throw new NotSupportedException();

        public void LoadDeviceOrder(IEnumerable<SteampowerDevicePoint> points, IEnumerable<MeasurementNodeDto> nodes) =>
            throw new NotSupportedException();

        public void ResetDerivedValues(IEnumerable<MeasurementNodeDto> nodes) =>
            throw new NotSupportedException();

        public string GetComPort(SteampowerDevicePoint device) => device.PortName;
    }

    internal sealed class RecordingPointDataService : IPointDataService
    {
        public IReadOnlyList<PowerReadingDto> PowerReadings { get; init; } = [];
        public IReadOnlyList<EnergyReadingDto> EnergyReadings { get; init; } = [];
        public IReadOnlyList<EnergyReadingDto> PreviousEnergyReadings { get; init; } = [];
        public (int[] Ids, DateTime From, DateTime ToExclusive)? PowerQuery { get; private set; }
        public (int[] Ids, DateTime From, DateTime ToExclusive)? EnergyQuery { get; private set; }
        public (int[] Ids, DateTime BeforeExclusive)? PreviousEnergyQuery { get; private set; }

        public Task<IEnumerable<(int id, DateTime date)>> GetLastPowerDates(CancellationToken Cancel = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<PowerReadingDto>> GetPowerReadingsAsync(
            IReadOnlyCollection<int> accPointIds,
            DateTime fromInclusive,
            DateTime toExclusive,
            CancellationToken cancellationToken = default)
        {
            PowerQuery = (accPointIds.ToArray(), fromInclusive, toExclusive);
            return Task.FromResult(PowerReadings);
        }

        public Task<IReadOnlyList<EnergyReadingDto>> GetEnergyReadingsAsync(
            IReadOnlyCollection<int> accPointIds,
            DateTime fromInclusive,
            DateTime toExclusive,
            CancellationToken cancellationToken = default)
        {
            EnergyQuery = (accPointIds.ToArray(), fromInclusive, toExclusive);
            return Task.FromResult(EnergyReadings);
        }

        public Task<IReadOnlyList<EnergyReadingDto>> GetLatestEnergyReadingsBeforeAsync(
            IReadOnlyCollection<int> accPointIds,
            DateTime beforeExclusive,
            CancellationToken cancellationToken = default)
        {
            PreviousEnergyQuery = (accPointIds.ToArray(), beforeExclusive);
            return Task.FromResult(PreviousEnergyReadings);
        }

        public Task<IReadOnlyList<EnergyReadingDto>> GetLatestEnergyReadingsInRangeAsync(
            IReadOnlyCollection<int> accPointIds,
            DateTime fromInclusive,
            DateTime toInclusive,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public SteampowerCalculationRunReadings? RunReadings { get; init; }
        public int RunLoads { get; private set; }

        public Task<SteampowerCalculationRunReadings> LoadCalculationRunReadingsAsync(
            IReadOnlyCollection<int> powerPointIds,
            IReadOnlyCollection<int> energyPointIds,
            IReadOnlyCollection<int> dailyPointIds,
            ReportPeriod period,
            CancellationToken cancellationToken = default)
        {
            RunLoads++;
            return Task.FromResult(RunReadings ?? throw new NotSupportedException());
        }

        public Task<int> ExecuteBatchCommand(IEnumerable<IDbCommandContext> pointDatas, CancellationToken Cancel = default) =>
            throw new NotSupportedException();
    }

    internal sealed class EmptyCalculationCache : ISteampowerCalculationCache
    {
        public Task<T?> TryGetAsync<T>(string key, TimeSpan lifetime, CancellationToken cancellationToken) =>
            Task.FromResult<T?>(default);

        public Task<T?> TryGetPermanentAsync<T>(string key, CancellationToken cancellationToken) =>
            Task.FromResult<T?>(default);

        public Task StoreAsync<T>(string key, T value, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task RemoveAsync(IReadOnlyList<string> keys, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task ClearAllAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
