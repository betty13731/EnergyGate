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
    public async Task LoadWorkspaceDataFromSnapshotAsync_CurrentTreeLoadsPointsAndTemplates()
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
        var service = new SteampowerWorkspaceService(
            new UnusedArchiveSnapshotService(),
            workspaceData,
            new UnusedArchivedWorkspaceRecalculationService());

        var snapshot = await workspaceData.CreateCalculationRunSnapshotAsync(
            new ReportPeriod(new DateTime(2026, 12, 4), ArchivePeriod.Monthly), CalculationStructureChoice.CurrentTree);
        var result = await service.LoadWorkspaceDataFromSnapshotAsync(snapshot, saveNewArchive: false);

        Assert.AreEqual(workspace[0].Id, result.Workspace.Single().Id);
        Assert.AreEqual(templates[0].Id, result.Templates.Single().Id);
        Assert.IsTrue(workspaceData.ForceCurrentTree);
        Assert.AreEqual(1, workspaceData.PointDataLoadCount);
    }

    private sealed class RecordingWorkspaceDataService(
        List<MeasurementNodeDto> workspace,
        List<MeasurementNodeDto> templates) : ISteampowerWorkspaceDataService
    {
        public bool ForceCurrentTree { get; private set; }
        public int PointDataLoadCount { get; private set; }

        public Task<InputWorkspace> LoadInputWorkspaceAsync(ReportPeriod period, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<CalculationSnapshot> CreateCalculationRunSnapshotAsync(
            ReportPeriod period,
            CalculationStructureChoice structureChoice,
            CancellationToken cancellationToken = default)
        {
            ForceCurrentTree = structureChoice == CalculationStructureChoice.CurrentTree;
            return Task.FromResult(new CalculationSnapshot(period, structureChoice, false)
            {
                CurrentWorkspace = workspace, Templates = templates, MeasurementsLoaded = true
            });
        }

        public Task LoadCurrentCalculationRunDataAsync(
            CalculationSnapshot snapshot,
            CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<IReadOnlyList<SteampowerDevicePoint>> LoadDevicePointsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SteampowerDevicePoint>>([]);

        public Task<List<MeasurementNodeDto>> LoadCurrentTreeAsync(CancellationToken cancellationToken, bool templatesOnly = false) =>
            Task.FromResult(templates);

        public Task<List<MeasurementNodeDto>> LoadArchivedTreeAsync(ReportPeriod period, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public void LoadCurrentPointDataFromSnapshot(
            List<MeasurementNodeDto> nodes,
            ReportPeriod period,
            CalculationSnapshot snapshot) => PointDataLoadCount++;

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

    private sealed class UnusedArchiveSnapshotService : IArchiveSnapshotService
    {
        public Task SaveArchiveSnapshotAsync(IReadOnlyList<MeasurementNodeDto> nodes, ReportPeriod period, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
        public Task ReplaceArchiveTreeAsync(IReadOnlyList<MeasurementNodeDto> nodes, ReportPeriod period, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task SetArchiveFrozenAsync(ReportPeriod period, bool frozen, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class UnusedArchivedWorkspaceRecalculationService : IArchivedWorkspaceRecalculationService
    {
        public CalculationReconciliation Reconcile(CalculationSnapshot snapshot) =>
            throw new NotSupportedException();
    }
}
