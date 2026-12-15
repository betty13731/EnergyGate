namespace EnergyGate.WebApi;

internal sealed record HealthResponse(
    string Status,
    string Service,
    DateTimeOffset CheckedAt);
