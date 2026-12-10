namespace EnergyGate.Web.Contracts.Common;

public sealed record HealthResponse(
    string Status,
    string Service,
    DateTimeOffset CheckedAt);
