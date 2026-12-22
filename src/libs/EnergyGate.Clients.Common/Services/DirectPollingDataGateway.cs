using EnergyGate.Common.Abstractions;
using EnergyGate.Common.Contracts.DevicePolling;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Services;
using EnergyGate.DeviceFactory.Abstractions;

namespace EnergyGate.Clients.Common.Services;

/// <summary>Получает конфигурацию и сохраняет результаты опроса через бизнес-сервисы в текущем процессе.</summary>
public class DirectPollingDataGateway : IPollingDataGateway
{
    private readonly IVirtualPortService _virtualPortService;
    private readonly IPointDataService _pointDataService;

    public DirectPollingDataGateway(
        IVirtualPortService virtualPortService,
        IPointDataService pointDataService)
    {
        _virtualPortService = virtualPortService;
        _pointDataService = pointDataService;
    }

    public Task<IEnumerable<VirtualPortDto>?> GetPortsAsync(CancellationToken cancellationToken = default) =>
        _virtualPortService.GetAllPorts(cancellationToken);

    public Task<IEnumerable<(int Id, DateTime Date)>> GetLastPowerDatesAsync(CancellationToken cancellationToken = default) =>
        _pointDataService.GetLastPowerDates(cancellationToken);

    public Task UpdatePointsAsync(IEnumerable<AccPointDto>? points, CancellationToken cancellationToken = default) =>
        _virtualPortService.UpdatePoints(points, cancellationToken);

    public async Task<DevicePollingBatchAcknowledgement> SavePollingBatchAsync(DevicePollingBatch batch, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(batch);
        var commands = PollingBatchCommands.Create(batch);
        if (commands.Length > 0)
            await _pointDataService.ExecuteBatchCommand(commands, cancellationToken);

        return new DevicePollingBatchAcknowledgement(batch.BatchId, true, commands.Length);
    }
}
