using EnergyGate.Common.Enums;

namespace EnergyGate.Clients.Models;
public class DeviceItem
{
    public Unit Unit { get; set; }
    public int Id { get; set; }
    public int ParentId { get; set; }
    public string Description { get; set; }
    public bool Status { get; set; }
    public string? Message { get; set;}
}



