using System.Text.Json.Serialization;

namespace EnergyGate.Common.Options;

/// <summary>Основной TCP alias и порт проверки доступности.</summary>
public record PortAliasOptions
{
    [JsonPropertyName("alias")]
    public string Alias { get; init; } = string.Empty;

    [JsonPropertyName("alias1")]
    public string Alias1 { get; init; } = string.Empty;
}