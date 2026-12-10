using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Abstractions;

public record SteampowerDevicePoint(AccPointDto Point, string PortName, int PortOrder);

public interface ISteampowerWorkspaceDataService
{
    Task<IReadOnlyList<SteampowerDevicePoint>> LoadDevicePointsAsync(CancellationToken cancellationToken = default);
    Task<(bool Archived, List<MeasurementNodeDto> Nodes)> LoadWorkspaceTreeAsync(
        ReportPeriod period,
        CancellationToken cancellationToken,
        bool forceCurrentTree = false);
    Task<List<MeasurementNodeDto>> LoadCurrentTreeAsync(CancellationToken cancellationToken, bool templatesOnly = false);
    Task<List<MeasurementNodeDto>> LoadArchivedTreeAsync(ReportPeriod period, CancellationToken cancellationToken);
    Task LoadCurrentPointDataAsync(List<MeasurementNodeDto> nodes, ReportPeriod period, CancellationToken cancellationToken);
    void LoadDeviceMetadata(IEnumerable<SteampowerDevicePoint> points, List<MeasurementNodeDto> nodes);
    void ApplyCurrentDeviceMetadataToArchivedNodes(IEnumerable<SteampowerDevicePoint> points, IEnumerable<MeasurementNodeDto> nodes);
    void ApplyCurrentPointNamesToArchivedTemplates(IEnumerable<SteampowerDevicePoint> points, IEnumerable<MeasurementNodeDto> nodes);
    void LoadDeviceOrder(IEnumerable<SteampowerDevicePoint> points, IEnumerable<MeasurementNodeDto> nodes);
    void ResetDerivedValues(IEnumerable<MeasurementNodeDto> nodes);
    string GetComPort(SteampowerDevicePoint device);
}