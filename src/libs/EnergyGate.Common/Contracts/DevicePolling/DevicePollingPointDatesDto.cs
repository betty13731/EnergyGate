namespace EnergyGate.Common.Contracts.DevicePolling;

public sealed record DevicePollingPointDatesDto(int AccPointId, DateTime? DeviceDate, DateTime? LogDate);
