namespace EnergyGate.Core.BusinessLogic.Abstractions;

/// <summary>Выполняет пакетные команды записи показаний power и energy.</summary>
public interface IPointDataService
{
    Task<IEnumerable<(int id, DateTime date)>> GetLastPowerDates(CancellationToken Cancel = default);
    Task<int> ExecuteBatchCommand(IEnumerable<IDbCommandContext> pointDatas, CancellationToken Cancel = default);
}
