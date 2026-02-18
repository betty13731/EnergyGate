using EnergyGate.Common.Enums;
using EnergyGate.Common.Abstractions;
namespace EnergyGate.Clients.Common.Models;
public class DeviceItem
{
    public Unit Unit { get; set; }
    public int Id { get; set; }
    public int ParentId { get; set; }
    public string Description { get; set; }
    public ObjectStatus Status { get; set; }
}



