using System.Text.Json;
using System.Text.Json.Serialization;
using EnergyGate.Common.Enums;

namespace EnergyGate.Common.Contracts.DevicePolling;

/// <summary>Пакет результатов одного цикла опроса; идентификатор сохраняется при повторной отправке.</summary>
public sealed record DevicePollingBatch(
    [property: JsonPropertyName("batchId")] Guid BatchId,
    [property: JsonPropertyName("results")] IReadOnlyList<DevicePollingResult> Results)
{
    public static DevicePollingBatch Create(IEnumerable<DevicePollingResult> results) =>
        new(Guid.NewGuid(), results.ToArray());
}

public sealed record DevicePollingResult(
    [property: JsonPropertyName("commandType")]
    [property: JsonConverter(typeof(JsonStringEnumConverter<DbCommandType>))]
    DbCommandType CommandType,
    [property: JsonPropertyName("parameters")] JsonElement Parameters)
{
    public static DevicePollingResult Create(
        DbCommandType commandType,
        params (string Name, object Value)[] parameters) =>
        new(commandType, JsonSerializer.SerializeToElement(
            parameters.ToDictionary(parameter => parameter.Name, parameter => parameter.Value)));
}

public sealed record DevicePollingBatchAcknowledgement(
    [property: JsonPropertyName("batchId")] Guid BatchId,
    [property: JsonPropertyName("completed")] bool Completed,
    [property: JsonPropertyName("processedCount")] int ProcessedCount)
{
    public string? EnsureMatches(DevicePollingBatch batch)
    {
        if (BatchId == batch.BatchId && Completed && ProcessedCount == batch.Results.Count)
            return null;

        return $"Polling batch {batch.BatchId} was not fully acknowledged. " +
            $"Completed: {Completed}, processed: {ProcessedCount}, expected: {batch.Results.Count}.";
    }
}
