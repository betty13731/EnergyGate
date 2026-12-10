using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Services;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class SteampowerWorkspaceServiceTests
{
    [TestMethod]
    public async Task LoadWorkspaceDataAsync_CurrentTreeLoadsPointsAndCachesWorkspace()
    {
        var workspace = new List<MeasurementNodeDto>
        {
            new() { Id = 1, Name = "Point", Type = ObjectType.Point, DocId = DocumentType.Points, Data = DataType.Power }
        };
        var templates = new List<MeasurementNodeDto>
        {
            new() { Id = 2, Name = "Template", Type = ObjectType.Group, DocId = DocumentType.BalanceTemplate }
        };
        var workspaceData = new RecordingWorkspaceDataService(workspace, templates);
        var cache = new RecordingCalculationCache();
        var service = new SteampowerWorkspaceService(
            cache,
            new UnusedArchiveSnapshotService(),
            workspaceData,
            new UnusedArchiveComparisonService(),
            new UnusedArchivedWorkspaceRecalculationService());

        var result = await service.LoadWorkspaceDataAsync(
            new ReportPeriod(new DateTime(2026, 12, 4), ArchivePeriod.Monthly),
            forceReload: true,
            saveNewArchive: false,
            structureChoice: CalculationStructureChoice.CurrentTree);

        Assert.AreSame(workspace[0], result.Workspace.Single());
        Assert.AreSame(templates[0], result.Templates.Single());
        Assert.IsTrue(workspaceData.ForceCurrentTree);
        Assert.AreEqual(1, workspaceData.PointDataLoadCount);
        Assert.AreEqual(1, cache.StoredValues.Count);
        Assert.IsTrue(cache.StoredValues.Single().Key.Contains("current-tree-workspace-v2", StringComparison.Ordinal));
    }

    private sealed class RecordingWorkspaceDataService(
        List<MeasurementNodeDto> workspace,
        List<MeasurementNodeDto> templates) : ISteampowerWorkspaceDataService
    {
        public bool ForceCurrentTree { get; private set; }
        public int PointDataLoadCount { get; private set; }

        public Task<IReadOnlyList<SteampowerDevicePoint>> LoadDevicePointsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SteampowerDevicePoint>>([]);

        public Task<(bool Archived, List<MeasurementNodeDto> Nodes)> LoadWorkspaceTreeAsync(
            ReportPeriod period,
            CancellationToken cancellationToken,
            bool forceCurrentTree = false)
        {
            ForceCurrentTree = forceCurrentTree;
            return Task.FromResult((false, workspace));
        }

        public Task<List<MeasurementNodeDto>> LoadCurrentTreeAsync(CancellationToken cancellationToken, bool templatesOnly = false) =>
            Task.FromResult(templates);

        public Task<List<MeasurementNodeDto>> LoadArchivedTreeAsync(ReportPeriod period, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task LoadCurrentPointDataAsync(List<MeasurementNodeDto> nodes, ReportPeriod period, CancellationToken cancellationToken)
        {
            PointDataLoadCount++;
            return Task.CompletedTask;
        }

        public void LoadDeviceMetadata(IEnumerable<SteampowerDevicePoint> points, List<MeasurementNodeDto> nodes) { }
        public void ApplyCurrentDeviceMetadataToArchivedNodes(IEnumerable<SteampowerDevicePoint> points, IEnumerable<MeasurementNodeDto> nodes) =>
            throw new NotSupportedException();
        public void ApplyCurrentPointNamesToArchivedTemplates(IEnumerable<SteampowerDevicePoint> points, IEnumerable<MeasurementNodeDto> nodes) =>
            throw new NotSupportedException();
        public void LoadDeviceOrder(IEnumerable<SteampowerDevicePoint> points, IEnumerable<MeasurementNodeDto> nodes) =>
            throw new NotSupportedException();
        public void ResetDerivedValues(IEnumerable<MeasurementNodeDto> nodes) => throw new NotSupportedException();
        public string GetComPort(SteampowerDevicePoint device) => throw new NotSupportedException();
    }

    private sealed class RecordingCalculationCache : ISteampowerCalculationCache
    {
        public Dictionary<string, object> StoredValues { get; } = [];

        public Task<T?> TryGetAsync<T>(string key, TimeSpan lifetime, CancellationToken cancellationToken) =>
            Task.FromResult<T?>(default);

        public Task<T?> TryGetPermanentAsync<T>(string key, CancellationToken cancellationToken) =>
            Task.FromResult<T?>(default);

        public Task StoreAsync<T>(string key, T value, CancellationToken cancellationToken)
        {
            StoredValues[key] = value!;
            return Task.CompletedTask;
        }

        public Task RemoveAsync(IReadOnlyList<string> keys, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task ClearAllAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class UnusedArchiveSnapshotService : ISteampowerArchiveSnapshotService
    {
        public Task SaveArchiveSnapshotAsync(IReadOnlyList<MeasurementNodeDto> nodes, ReportPeriod period, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
        public Task ReplaceArchiveTreeAsync(IReadOnlyList<MeasurementNodeDto> nodes, ReportPeriod period, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<int> DeleteArchiveTreeAsync(ReportPeriod period, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<int> DeleteArchiveTreeDataAsync(ReportPeriod period, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task ClearCalculationCacheAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task ClearPeriodCalculationCacheAsync(ReportPeriod period, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class UnusedArchiveComparisonService : ISteampowerArchiveComparisonService
    {
        public IReadOnlyList<PointStateAuditRow> CompareArchivedPointState(
            IEnumerable<MeasurementNodeDto> archivedNodes,
            IEnumerable<SteampowerDevicePoint> currentPoints) => throw new NotSupportedException();
        public Dictionary<string, double?> CaptureAuditValues(MeasurementNodeDto node) => throw new NotSupportedException();
        public bool HasArchiveCalculationChanges(
            IEnumerable<MeasurementNodeDto> recalculated,
            IReadOnlyDictionary<int, Dictionary<string, double?>> archivedValues) => throw new NotSupportedException();
        public IReadOnlyList<CalculationAuditRow> ComparePointPeriodMeasurements(
            IReadOnlyList<MeasurementNodeDto> nodes,
            IReadOnlyDictionary<int, Dictionary<string, double?>> archivedValues) => throw new NotSupportedException();
        public IReadOnlyList<CalculationAuditRow> CompareRecalculatedValues(
            IEnumerable<MeasurementNodeDto> nodes,
            IReadOnlyDictionary<int, Dictionary<string, double?>> archivedValues) => throw new NotSupportedException();
    }

    private sealed class UnusedArchivedWorkspaceRecalculationService : ISteampowerArchivedWorkspaceRecalculationService
    {
        public Task PrepareForRecalculationAsync(
            List<MeasurementNodeDto> nodes,
            IReadOnlyList<SteampowerDevicePoint> points,
            IReadOnlyList<PointStateAuditRow> pointStateChanges,
            ReportPeriod period,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public void RecalculateDerivedValues(List<MeasurementNodeDto> nodes) => throw new NotSupportedException();
    }
}
