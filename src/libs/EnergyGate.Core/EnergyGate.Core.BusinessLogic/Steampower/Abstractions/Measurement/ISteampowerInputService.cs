using EnergyGate.Common.Enums;

namespace EnergyGate.Core.BusinessLogic.Abstractions;

public interface ISteampowerInputService
{
    Task SaveInputAsync(
        int id,
        DateTime date,
        double value,
        DataType data,
        CancellationToken cancellationToken = default);
}
