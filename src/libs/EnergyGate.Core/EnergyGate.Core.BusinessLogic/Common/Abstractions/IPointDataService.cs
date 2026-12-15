using EnergyGate.Core.BusinessLogic.Contracts;

using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Abstractions;

/// <summary>Читает и пакетно записывает показания power и energy.</summary>
public interface IPointDataService
{
    Task<IEnumerable<(int id, DateTime date)>> GetLastPowerDates(CancellationToken Cancel = default);
    Task<IReadOnlyList<PowerReadingDto>> GetPowerReadingsAsync(
        IReadOnlyCollection<int> accPointIds,
        DateTime fromInclusive,
        DateTime toExclusive,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<EnergyReadingDto>> GetEnergyReadingsAsync(
        IReadOnlyCollection<int> accPointIds,
        DateTime fromInclusive,
        DateTime toExclusive,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<EnergyReadingDto>> GetLatestEnergyReadingsBeforeAsync(
        IReadOnlyCollection<int> accPointIds,
        DateTime beforeExclusive,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<EnergyReadingDto>> GetLatestEnergyReadingsInRangeAsync(
        IReadOnlyCollection<int> accPointIds,
        DateTime fromInclusive,
        DateTime toInclusive,
        CancellationToken cancellationToken = default);
    Task<SteampowerCalculationRunReadings> LoadCalculationRunReadingsAsync(
        IReadOnlyCollection<int> powerPointIds,
        IReadOnlyCollection<int> energyPointIds,
        IReadOnlyCollection<int> dailyPointIds,
        ReportPeriod period,
        CancellationToken cancellationToken = default);
    Task<int> ExecuteBatchCommand(IEnumerable<IDbCommandContext> pointDatas, CancellationToken Cancel = default);
}
