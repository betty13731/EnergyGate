using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Abstractions;

public record SteampowerDevicePoint(AccPointDto Point, string PortName, int PortOrder);

public interface ISteampowerWorkspaceDataService
{
    Task<CalculationSnapshot> CreateCalculationRunSnapshotAsync(
        ReportPeriod period,
        CalculationStructureChoice structureChoice,
        CancellationToken cancellationToken = default);
    Task LoadCurrentCalculationRunDataAsync(
        CalculationSnapshot snapshot,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SteampowerDevicePoint>> LoadDevicePointsAsync(CancellationToken cancellationToken = default);
    Task<InputWorkspace> LoadInputWorkspaceAsync(ReportPeriod period, CancellationToken cancellationToken = default);
    Task<List<MeasurementNodeDto>> LoadCurrentTreeAsync(CancellationToken cancellationToken, bool templatesOnly = false);
    Task<List<MeasurementNodeDto>> LoadArchivedTreeAsync(ReportPeriod period, CancellationToken cancellationToken);
    void LoadCurrentPointDataFromSnapshot(
        List<MeasurementNodeDto> nodes,
        ReportPeriod period,
        CalculationSnapshot snapshot);
    void LoadDeviceMetadata(IEnumerable<SteampowerDevicePoint> points, List<MeasurementNodeDto> nodes);
    void ApplyCurrentDeviceMetadataToArchivedNodes(IEnumerable<SteampowerDevicePoint> points, IEnumerable<MeasurementNodeDto> nodes);
    void ApplyCurrentPointNamesToArchivedTemplates(IEnumerable<SteampowerDevicePoint> points, IEnumerable<MeasurementNodeDto> nodes);
    void LoadDeviceOrder(IEnumerable<SteampowerDevicePoint> points, IEnumerable<MeasurementNodeDto> nodes);
    void ResetDerivedValues(IEnumerable<MeasurementNodeDto> nodes);
    string GetComPort(SteampowerDevicePoint device);
}
