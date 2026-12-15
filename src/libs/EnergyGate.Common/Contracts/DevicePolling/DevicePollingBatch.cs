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
    [property: JsonConverter(typeof(PollingCommandNameConverter))]
    DbCommandType CommandType,
    [property: JsonPropertyName("parameters")] JsonElement Parameters)
{
    public static DevicePollingResult Create(
        DbCommandType commandType,
        params (string Name, object Value)[] parameters) =>
        new(commandType, JsonSerializer.SerializeToElement(
            parameters.ToDictionary(parameter => parameter.Name, parameter => parameter.Value)));
}

internal sealed class PollingCommandNameConverter : JsonConverter<DbCommandType>
{
    public override DbCommandType Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String
            && reader.GetString()?.Trim() is { } name
            && Enum.TryParse<DbCommandType>(name, ignoreCase: true, out var command)
            && string.Equals(name, Enum.GetName(command), StringComparison.OrdinalIgnoreCase))
            return command;

        throw new JsonException("Polling commandType must be a single DbCommandType name.");
    }

    public override void Write(Utf8JsonWriter writer, DbCommandType value, JsonSerializerOptions options) =>
        writer.WriteStringValue(Enum.GetName(value) ?? throw new JsonException($"Unknown polling command type: {value}."));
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
