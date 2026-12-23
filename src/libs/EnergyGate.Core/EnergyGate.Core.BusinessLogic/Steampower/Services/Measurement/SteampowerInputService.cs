using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.DataAccess.Context;
using Microsoft.EntityFrameworkCore;

namespace EnergyGate.Core.BusinessLogic.Services;

public class SteampowerInputService(
    IPointDataService pointDataService,
    IDbContextFactory<DevicesContext> devicesContextFactory) : ISteampowerInputService
{
    public async Task SaveInputAsync(
        int id,
        DateTime date,
        double value,
        DataType data,
        CancellationToken cancellationToken = default)
    {
        var commandType = PollingBatchCommands.ManualCommandType(data);
        var command = PollingBatchCommands.CreateManualReading(commandType, id, date, value);
        await using var context = await devicesContextFactory.CreateDbContextAsync(cancellationToken);
        var point = await context.AccPoints.AsNoTracking()
            .Where(item => item.Id == id)
            .Select(item => new { item.Auto, item.Data })
            .SingleOrDefaultAsync(cancellationToken);
        if (point is null)
            throw new ArgumentException("Точка ручного ввода не найдена или отключена.", nameof(id));
        if (point.Auto)
            throw new ArgumentException("Ручной ввод разрешён только для точек в ручном режиме.", nameof(id));
        if (point.Data != data)
            throw new ArgumentException("Тип показания не совпадает с настройкой точки.", nameof(data));

        await pointDataService.ExecuteBatchCommand([command], cancellationToken);
    }
}
