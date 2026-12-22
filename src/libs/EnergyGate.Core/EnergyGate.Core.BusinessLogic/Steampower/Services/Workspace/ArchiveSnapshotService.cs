using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Services;

public class ArchiveSnapshotService(
    IArchiveDataService archiveDataService) : IArchiveSnapshotService
{
    public Task SetArchiveFrozenAsync(ReportPeriod period, bool frozen, CancellationToken cancellationToken) =>
        archiveDataService.SetArchiveFrozenAsync(period.Choice, period.Date, frozen, cancellationToken);

    public Task SaveArchiveSnapshotAsync(
        IReadOnlyList<MeasurementNodeDto> nodes,
        ReportPeriod period,
        CancellationToken cancellationToken) =>
        archiveDataService.SaveArchiveSnapshotAsync(
            period.Choice,
            period.Date,
            nodes.Select(SteampowerWorkspaceMapper.CreateArchiveTreeDataRow).ToList(),
            cancellationToken);

    public async Task ReplaceArchiveTreeAsync(
        IReadOnlyList<MeasurementNodeDto> nodes,
        ReportPeriod period,
        CancellationToken cancellationToken = default)
    {
        if (nodes.Count == 0)
            throw new InvalidOperationException("Нет строк расчёта для сохранения в архив.");

        var rows = nodes.Select(SteampowerWorkspaceMapper.CreateArchiveTreeDataRow).ToList();
        await archiveDataService.ReplaceArchiveTreeAsync(period.Choice, period.Date, rows, cancellationToken);
    }
}
