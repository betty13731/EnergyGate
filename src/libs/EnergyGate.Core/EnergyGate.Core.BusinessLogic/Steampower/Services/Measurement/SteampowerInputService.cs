using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;

namespace EnergyGate.Core.BusinessLogic.Services;

public class SteampowerInputService(IPointDataService pointDataService) : ISteampowerInputService
{
    public Task SaveInputAsync(
        int id,
        DateTime date,
        double value,
        DataType data,
        CancellationToken cancellationToken = default)
    {
        var commandType = PollingBatchCommands.ManualCommandType(data);
        var command = PollingBatchCommands.CreateManualReading(commandType, id, date, value);
        return pointDataService.ExecuteBatchCommand([command], cancellationToken);
    }
}
