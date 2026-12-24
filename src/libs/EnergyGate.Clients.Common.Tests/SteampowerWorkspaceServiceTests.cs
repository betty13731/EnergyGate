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
            workspaceData,
            new UnusedArchivedWorkspaceRecalculationService());

        var snapshot = await workspaceData.CreateCalculationRunSnapshotAsync(
            new ReportPeriod(new DateTime(2026, 12, 4), ArchivePeriod.Monthly), CalculationStructureChoice.CurrentTree);
        var result = await service.LoadWorkspaceDataFromSnapshotAsync(snapshot);

        Assert.AreEqual(workspace[0].Id, result.Workspace.Single().Id);
        Assert.AreEqual(templates[0].Id, result.Templates.Single().Id);
        Assert.IsTrue(workspaceData.ForceCurrentTree);
        Assert.AreEqual(1, workspaceData.PointDataLoadCount);
    }

    [TestMethod]
    public async Task LoadWorkspaceDataFromSnapshotAsync_CanSkipConventionalDerivedValues()
    {
        var workspace = new List<MeasurementNodeDto>
        {
            new() { Id = 36, Type = ObjectType.Point, DocId = DocumentType.Points,
                Accounting = 100, Coefficient = 1.2 },
            new() { Id = 21, ParentId = 1, Type = ObjectType.Point, DocId = DocumentType.BalanceTemplate,
                TypeId = 36, Sign = "+", Koe = 2 }
        };
        var workspaceData = new RecordingWorkspaceDataService(workspace, []);
        var service = new SteampowerWorkspaceService(
            workspaceData,
            new UnusedArchivedWorkspaceRecalculationService());
        var snapshot = await workspaceData.CreateCalculationRunSnapshotAsync(
            new ReportPeriod(new DateTime(2026, 12, 20), ArchivePeriod.SecondDecade),
            CalculationStructureChoice.CurrentTree);

        var conventional = await service.LoadWorkspaceDataFromSnapshotAsync(snapshot);
        var raw = await service.LoadWorkspaceDataFromSnapshotAsync(snapshot, applyConventionalCalculation: false);

        Assert.AreEqual(240d, conventional.Workspace.Single(node => node.Id == 21).ApPPlus);
        Assert.IsNull(raw.Workspace.Single(node => node.Id == 21).ApPPlus);
        Assert.AreEqual(100d, raw.Workspace.Single(node => node.Id == 36).Accounting);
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

    private sealed class UnusedArchivedWorkspaceRecalculationService : IArchivedWorkspaceRecalculationService
    {
        public CalculationReconciliation Reconcile(CalculationSnapshot snapshot) =>
            throw new NotSupportedException();
    }
}
