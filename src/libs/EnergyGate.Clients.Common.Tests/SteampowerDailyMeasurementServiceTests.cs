using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.Domen.Contracts;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Services;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class SteampowerDailyMeasurementServiceTests
{
    [TestMethod]
    public void DailyMeasurements_PreserveZeroKlfAndDefaultOnlyMissingValues()
    {
        var powerWithZero = new DailyMeasurementDto
        {
            Data = DataType.Power, PowerValue = 12, StartValue = 2, EndValue = 7, Klf = 0
        };
        var energyWithZero = new DailyMeasurementDto
        {
            Data = DataType.Energy, StartValue = 2, EndValue = 7, Klf = 0
        };
        var powerWithoutKlf = new DailyMeasurementDto { Data = DataType.Power, PowerValue = 12 };
        var energyWithoutKlf = new DailyMeasurementDto { Data = DataType.Energy, StartValue = 2, EndValue = 7 };

        Assert.AreEqual(0d, powerWithZero.KlfConsumption);
        Assert.AreEqual(0d, powerWithZero.AccountingValue);
        Assert.AreEqual(0d, energyWithZero.KlfConsumption);
        Assert.AreEqual(0d, energyWithZero.AccountingValue);
        Assert.AreEqual(12d, powerWithoutKlf.AccountingValue);
        Assert.AreEqual(5d, energyWithoutKlf.AccountingValue);
    }

    [TestMethod]
    public async Task Snapshot_EmptyReadingsReturnNoRows()
    {
        var snapshot = Snapshot(new ReportPeriod(new DateTime(2026, 2, 10), ArchivePeriod.FirstDecade), []);
        var result = await new SteampowerDailyMeasurementService(Workspace()).LoadDailyMeasurementsFromSnapshotAsync(snapshot);
        Assert.AreEqual(0, result.Count);
    }

    [TestMethod]
    public async Task Snapshot_AveragesPowerDuplicatesByHour()
    {
        var period = new ReportPeriod(new DateTime(2026, 2, 10), ArchivePeriod.FirstDecade);
        var snapshot = Snapshot(period,
        [
            new(1, new DateTime(2026, 2, 10, 8, 0, 0), 10),
            new(1, new DateTime(2026, 2, 10, 8, 30, 0), 14),
            new(1, new DateTime(2026, 2, 10, 9, 0, 0), 3),
            new(1, new DateTime(2026, 2, 10, 9, 45, 0), 9)
        ]);
        var service = new SteampowerDailyMeasurementService(Workspace());
        var result = await service.LoadDailyMeasurementsFromSnapshotAsync(snapshot);
        var row = result.Single();
        Assert.AreEqual(1, row.DeviceId);
        Assert.AreEqual(new DateTime(2026, 2, 10), row.Date);
        Assert.AreEqual(18d, row.PowerValue);
    }

    private static CalculationSnapshot Snapshot(ReportPeriod period, IReadOnlyList<PowerReadingDto> readings)
    {
        var snapshot = new CalculationSnapshot(period, CalculationStructureChoice.CurrentTree, false) { MeasurementsLoaded = true };
        typeof(CalculationSnapshot).GetProperty(nameof(CalculationSnapshot.DevicePoints))!.SetValue(snapshot,
            new SteampowerDevicePoint[] { new(new AccPointDto { Id = 1, Name = "Device 1", Data = DataType.Power, Klf = 1 }, "COM1", 1) });
        typeof(CalculationSnapshot).GetProperty(nameof(CalculationSnapshot.Readings))!.SetValue(snapshot,
            new CalculationReadings(readings, [], [], [], [], []));
        return snapshot;
    }

    internal sealed class RecordingPointDataService : IPointDataService
    {
        public CalculationReadings? RunReadings { get; init; }
        public int RunLoads { get; private set; }
        public Task<CalculationReadings> LoadCalculationRunReadingsAsync(IReadOnlyCollection<int> powerPointIds,
            IReadOnlyCollection<int> energyPointIds, IReadOnlyCollection<int> dailyPointIds, ReportPeriod period,
            CancellationToken cancellationToken = default, bool refresh = false)
        {
            RunLoads++;
            return Task.FromResult(RunReadings ?? throw new NotSupportedException());
        }
        public Task<IEnumerable<(int id, DateTime date)>> GetLastPowerDates(CancellationToken Cancel = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<PowerReadingDto>> GetPowerReadingsAsync(IReadOnlyCollection<int> ids, DateTime from, DateTime to, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<EnergyReadingDto>> GetEnergyReadingsAsync(IReadOnlyCollection<int> ids, DateTime from, DateTime to, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<EnergyReadingDto>> GetLatestEnergyReadingsBeforeAsync(IReadOnlyCollection<int> ids, DateTime before, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<int> ExecuteBatchCommand(IEnumerable<IDbCommandContext> commands, CancellationToken Cancel = default) => throw new NotSupportedException();
    }

    private static ISteampowerWorkspaceDataService Workspace() =>
        System.Reflection.DispatchProxy.Create<ISteampowerWorkspaceDataService, WorkspaceProxy>();

    public class WorkspaceProxy : System.Reflection.DispatchProxy
    {
        protected override object? Invoke(System.Reflection.MethodInfo? method, object?[]? args) =>
            method?.Name == nameof(ISteampowerWorkspaceDataService.GetComPort) ? "COM1" : throw new NotSupportedException();
    }
}
