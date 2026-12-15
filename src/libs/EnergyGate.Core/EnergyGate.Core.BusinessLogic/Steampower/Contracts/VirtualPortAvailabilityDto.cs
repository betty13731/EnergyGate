using EnergyGate.Common.Enums;
using System.Text.Json.Serialization;

namespace EnergyGate.Core.BusinessLogic.Contracts;

public record VirtualPortAvailabilityDto(
    int PortId,
    [property: JsonConverter(typeof(JsonStringEnumConverter<Status>))] Status Status);
