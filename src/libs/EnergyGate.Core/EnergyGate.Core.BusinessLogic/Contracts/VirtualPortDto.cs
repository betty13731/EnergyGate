 using EnergyGate.Common.Enums;

namespace EnergyGate.Core.BusinessLogic.Contracts;

public class VirtualPortDto
{
    public int Id { get; set; }
    public string Name { get; set; }
    public string NetAddress { get; set; }
    public string Location { get; set; }
    public int Order { get; set; }
    public PortsFamily Family { get; set; }
    public int ReqInterval { get; set; } = 15;
 //   public bool IsPoll { get; set; } = true;
    public string Alias { get; set; }     

    public virtual ICollection<AccPointDto> AccPoints { get; set; }
    public override string ToString() => $"{Family} Id/Addr [{Id}/{NetAddress} {Name}:{Alias} ]";
}
