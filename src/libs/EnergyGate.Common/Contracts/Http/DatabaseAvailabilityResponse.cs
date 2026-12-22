namespace EnergyGate.Common.Contracts.Http;

public sealed record DatabaseAvailabilityResponse(
    string Name,
    string Server,
    int Port,
    bool NetworkAvailable,
    bool ConnectionAvailable,
    string? NetworkMessage,
    string? ConnectionMessage,
    DateTime CheckedAt)
{
    public string? DatabaseName { get; init; }
}
