using EnergyGate.Common.Enums;

namespace EnergyGate.Core.BusinessLogic.Contracts;

public record VirtualPortSummaryDto(
    int Id,
    string Name,
    string? CoordinatesJson,
    string Location,
    PortsFamily Family,
    string Alias,
    ConnectFamily Connect,
    int AvailableCounterCount,
    int UnavailableCounterCount);
