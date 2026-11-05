using EnergyGate.Common.Enums;

namespace EnergyGate.Core.BusinessLogic.Contracts;

public record VirtualPortAvailabilityDto(int PortId, Status Status);
