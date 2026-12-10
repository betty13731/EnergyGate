namespace EnergyGate.Web.Contracts.Metering;

public sealed record EnergyReadingDto(int AccPointId, DateTime Date, double Ap);
public sealed record PowerReadingDto(int AccPointId, DateTime Date, double Ap);
public sealed record LastPowerDateDto(int AccPointId, DateTime Date);
