using EnergyGate.Common.Abstractions;
using EnergyGate.Common.Contracts.DevicePolling;
using EnergyGate.Common.Enums;
using EnergyGate.Common.Options;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Services;
using EnergyGate.DeviceFactory.Abstractions;

namespace EnergyGate.Clients.Common.Services;

/// <summary>Получает конфигурацию и сохраняет результаты опроса через бизнес-сервисы в текущем процессе.</summary>
public sealed class DirectDeviceDataGateway : IDeviceDataGateway
{
    private readonly DbConnectionOptions _dbOptions;
    private readonly IVirtualPortService _virtualPortService;
    private readonly IPointDataService _pointDataService;

    public DirectDeviceDataGateway(
        DbConnectionOptions dbOptions,
        IVirtualPortService virtualPortService,
        IPointDataService pointDataService)
    {
        _dbOptions = dbOptions;
        _virtualPortService = virtualPortService;
        _pointDataService = pointDataService;
    }

    public Task<ObjectStatus> CheckDatabaseStatusAsync(CancellationToken cancellationToken = default) =>
        _dbOptions.GetServerStatus().WaitAsync(cancellationToken);

    public Task<IEnumerable<VirtualPortDto>?> GetPortsAsync(CancellationToken cancellationToken = default) =>
        _virtualPortService.GetAllPorts(cancellationToken);

    public Task<IEnumerable<(int Id, DateTime Date)>> GetLastPowerDatesAsync(CancellationToken cancellationToken = default) =>
        _pointDataService.GetLastPowerDates(cancellationToken);

    public Task UpdatePointsAsync(IEnumerable<AccPointDto>? points, CancellationToken cancellationToken = default) =>
        _virtualPortService.UpdatePoints(points, cancellationToken);

    public async Task<DevicePollingBatchAcknowledgement> SavePollingBatchAsync(DevicePollingBatch batch, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (batch.BatchId == Guid.Empty)
            throw new ArgumentException("Polling batch must have a non-empty ID.", nameof(batch));

        var commands = batch.Results.Select(ToDbCommand).ToArray();
        if (commands.Length > 0)
            await _pointDataService.ExecuteBatchCommand(commands, cancellationToken);

        return new DevicePollingBatchAcknowledgement(batch.BatchId, true, commands.Length);
    }

    private static IDbCommandContext ToDbCommand(DevicePollingResult result)
    {
        if (result.CommandType is not (
            DbCommandType.InsertEnergy or
            DbCommandType.InsertPower or
            DbCommandType.InsertVoltage or
            DbCommandType.InsertError or
            DbCommandType.UpdateInstant or
            DbCommandType.PowerHistorySproc or
            DbCommandType.InsertInquiry))
        {
            throw new ArgumentOutOfRangeException(nameof(result), result.CommandType, "Unsupported polling command type.");
        }

        if (result.Parameters.ValueKind != System.Text.Json.JsonValueKind.Object)
            throw new ArgumentException("Polling command parameters must be a JSON object.", nameof(result));

        var values = new Dictionary<string, object>();
        foreach (var property in result.Parameters.EnumerateObject())
        {
            values.Add(property.Name, property.Value.ValueKind switch
            {
                System.Text.Json.JsonValueKind.String when property.Name == "@date" => property.Value.GetDateTime(),
                System.Text.Json.JsonValueKind.String => property.Value.GetString()!,
                System.Text.Json.JsonValueKind.Number when property.Value.TryGetInt32(out var integer) => integer,
                System.Text.Json.JsonValueKind.Number => property.Value.GetDouble(),
                System.Text.Json.JsonValueKind.True => true,
                System.Text.Json.JsonValueKind.False => false,
                System.Text.Json.JsonValueKind.Null => DBNull.Value,
                _ => throw new ArgumentException($"Unsupported JSON value for polling parameter '{property.Name}'.", nameof(result))
            });
        }

        return new DbCommandContext(result.CommandType, values);
    }
}
