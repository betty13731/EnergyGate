namespace EnergyGate.Core.BusinessLogic.Abstractions;

public interface IPointDataService
{
    Task<IEnumerable<(int id, DateTime date)>> GetLastPowerDates(CancellationToken Cancel = default);
    Task<int> ExecuteBatchCommand(IEnumerable<IDbCommandContext> pointDatas, CancellationToken Cancel = default);
}
