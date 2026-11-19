namespace EnergyGate.Core.BusinessLogic.Contracts;

public record PortCounterDto(int Id, string Name, int Address, bool Active)
{
    public string DisplayName => $"{Name} (адрес {Address})";
}