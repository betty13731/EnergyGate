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
        var commandType = data switch
        {
            DataType.Power => DbCommandType.UpdatePower,
            DataType.Energy => DbCommandType.UpdateEnergy,
            _ => throw new ArgumentException($"Unsupported input type: {data}", nameof(data))
        };

        return pointDataService.ExecuteBatchCommand(
            [new DbCommandContext(commandType, new Dictionary<string, object>
            {
                ["@id"] = id,
                ["@date"] = date,
                ["@data0"] = value
            })], cancellationToken);
    }
}
