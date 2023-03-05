using EnergyGate.Domen;

namespace EnergyGate.DeviceFactory.Model;

public class VirtualPortDTO
{
    public int Id { get; set; }
    public string VirtualName { get; set; }
    public string NetAddress { get; set; }
    public string Location { get; set; }
    public int Order { get; set; }
    public TypeVirtualPort TypeVirtualPort { get; set; }
    public int ReqInterval { get; set; } = 15;
    public List<AccPointDTO> AccPoints { get; set; }
    public override string ToString()
    {
        return $"Id: {Id} {VirtualName} IP:{NetAddress} Type:{TypeVirtualPort}";
    }
}
