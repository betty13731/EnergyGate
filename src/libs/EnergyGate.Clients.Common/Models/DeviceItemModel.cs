using EnergyGate.Common.Enums;
using EnergyGate.Common.Abstractions;
using EnergyGate.Core.Domen.Contracts;
namespace EnergyGate.Clients.Common.Models;
public class DeviceItem
{
    public Unit Unit { get; set; }
    public int Id { get; set; }
    public int ParentId { get; set; }
    public string Description { get; set; }
    public string? Location { get; set; }
    public ObjectStatus Status { get; set; }
    public VirtualPortCoordinates? Coordinates { get; set; }
    public int AvailableCounterCount { get; set; }
    public int UnavailableCounterCount { get; set; }
}
