namespace EnergyGate.Common.Contracts.Http;

public sealed record ApiErrorResponse(
    string Code,
    string Message,
    string TraceId);
