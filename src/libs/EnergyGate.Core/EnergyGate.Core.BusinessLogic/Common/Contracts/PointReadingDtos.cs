namespace EnergyGate.Core.BusinessLogic.Contracts;

public record PowerReadingDto(int AccPointId, DateTime Date, double Ap);

public record EnergyReadingDto(int AccPointId, DateTime Date, double Ap);

public record LastPowerDateDto(int AccPointId, DateTime Date);
