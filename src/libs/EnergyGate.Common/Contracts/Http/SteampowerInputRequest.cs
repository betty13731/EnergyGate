using EnergyGate.Common.Enums;

namespace EnergyGate.Common.Contracts.Http;

public record SteampowerInputRequest(int Id, DateTime Date, double? Value, DataType Data);
