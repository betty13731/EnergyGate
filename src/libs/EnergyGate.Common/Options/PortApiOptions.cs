namespace EnergyGate.Common.Options;

/// <summary>Параметры API виртуального порта.</summary>
public record PortApiOptions
{
    public string User { get; init; } = string.Empty;
    public string Password { get; init; } = string.Empty;
    public string Port { get; init; } = string.Empty;
    public string PortNumber { get; init; } = string.Empty;
}