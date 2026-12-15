using System.Text.Json.Serialization;

namespace EnergyGate.Core.BusinessLogic.Contracts;

public record PortCounterDto(int Id, string Name, int Address, bool Active)
{
    [JsonIgnore]
    public string DisplayName => $"{Name} (адрес {Address})";
}
