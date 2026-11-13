using System.ComponentModel.DataAnnotations.Schema;
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using EnergyGate.Common.Enums;
using EnergyGate.Common.Options;
using EnergyGate.Core.Domen.Entities.Abstractions;

namespace EnergyGate.Core.Domen.Entities;

/// <summary>Конфигурация виртуального порта и подключённых к нему точек учёта.</summary>
[Table("coms")]
[Index(nameof(Name), Name = "ComPort")]
public class VirtualPort : IEntity<int>
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }
    [Column("Comport")]
    public string Name { get; set; }
    [Column("ComportIp")]
    public string NetAddress { get; set; }
    /// <summary>Географические и схемные координаты порта в JSON.</summary>
    [Column("Coordinates", TypeName = "json")]
    public string? CoordinatesJson { get; set; }
    public string Location { get; set; }
    public int Order { get; set; }
    [Column("TypeVirtualPort")]
    public PortsFamily Family { get; set; }
    public int ReqInterval { get; set; } = 15;
    public bool IsPoll { get; set; } = true;
    [Column("AliasOptions", TypeName = "json")]
    public PortAliasOptions Alias { get; set; } = new();
    [Column("Api", TypeName = "json")]
    public PortApiOptions? Api { get; set; } = new();

    public ConnectFamily Connect { get; set;  }

    public string HelperVersion { get; set; }


    public virtual ICollection<AccPoint> AccPoints { get; set; }
    public override string ToString() => $"{nameof(VirtualPort)} Id:{Id} {Name} IP:{NetAddress} Family:{Family}{HelperVersion} Alias:{Alias.Alias}{Connect}";
}