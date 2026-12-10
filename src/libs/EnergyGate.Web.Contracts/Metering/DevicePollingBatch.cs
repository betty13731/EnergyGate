using System.Text.Json;
using System.Text.Json.Serialization;

namespace EnergyGate.Web.Contracts.Metering;

public sealed record DevicePollingBatchDto(Guid BatchId, IReadOnlyList<DevicePollingResultDto> Results);

public sealed record DevicePollingResultDto(
    [property: JsonConverter(typeof(JsonStringEnumConverter<PollingCommandType>))]
    PollingCommandType CommandType,
    JsonElement Parameters);

public enum PollingCommandType
{
    UpdateInstant,
    InsertEnergy,
    InsertVoltage,
    InsertError,
    InsertPower,
    InsertInquiry,
    PowerHistorySproc
}

public sealed record DevicePollingBatchAcknowledgementDto(Guid BatchId, bool Completed, int ProcessedCount);
