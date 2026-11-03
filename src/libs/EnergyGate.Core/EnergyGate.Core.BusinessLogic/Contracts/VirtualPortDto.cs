 using EnergyGate.Common.Enums;

namespace EnergyGate.Core.BusinessLogic.Contracts;

/// <summary>Виртуальный порт вместе с загруженным списком точек учёта.</summary>
public class VirtualPortDto
{
    public int Id { get; set; }
    public string Name { get; set; }
    public string NetAddress { get; set; }
    /// <summary>Географические и схемные координаты порта в JSON.</summary>
    public string? CoordinatesJson { get; set; }
    public string Location { get; set; }
    public int Order { get; set; }
    public PortsFamily Family { get; set; }
    public int ReqInterval { get; set; } = 15;
 //   public bool IsPoll { get; set; } = true;
    public string Alias { get; set; }

    public string ApiUser { get; set; }
    
    public string ApiPassHashed { get; set; }
    public string ApiPort { get; set; }
    public string PortNumber { get; set; }
    public ConnectFamily Connect { get; set; }

    public string HelperVersion { get; set; }

    public int AvailableCounterCount { get; set; }
    public int UnavailableCounterCount { get; set; }
    public virtual ICollection<AccPointDto> AccPoints { get; set; } = [];
    public override string ToString() => $"{Family} Id/Addr [{Id}/{NetAddress} {Name}]";
}
