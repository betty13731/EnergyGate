 using EnergyGate.Common.Enums;
using EnergyGate.Common.Options;

namespace EnergyGate.Core.BusinessLogic.Contracts;

/// <summary>Виртуальный порт вместе с загруженным списком точек учёта.</summary>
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
    public PortAliasOptions Alias { get; set; } = new();

    public PortApiOptions? Api { get; set; } = new();
    public ConnectFamily Connect { get; set; }

    public string HelperVersion { get; set; }

    public virtual ICollection<AccPointDto> AccPoints { get; set; } = [];
    public override string ToString() => $"{Family} Id/Addr [{Id}/{NetAddress} {Name}]";
}
