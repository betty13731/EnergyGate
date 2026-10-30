using System.ComponentModel.DataAnnotations.Schema;
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using EnergyGate.Common.Enums;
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
    /// <summary>Координаты порта в JSON-массиве [широта, долгота] для Yandex Maps.</summary>
    [Column("Coordinates", TypeName = "json")]
    public string? CoordinatesJson { get; set; }
    public string Location { get; set; }
    public int Order { get; set; }
    [Column("TypeVirtualPort")]
    public PortsFamily Family { get; set; }
    public int ReqInterval { get; set; } = 15;
    public bool IsPoll { get; set; } = true;
    [Column("Alias")]
    public string Alias { get; set; }
    public string ApiUser { get; set; }
    [Column("ApiPassword")]
    public string ApiPassHashed { get; set; }
    public string ApiPort { get; set; }
    public string PortNumber { get; set; }

    public ConnectFamily Connect { get; set;  }

    public string HelperVersion { get; set; }


    public virtual ICollection<AccPoint> AccPoints { get; set; }
    public override string ToString() => $"{nameof(VirtualPort)} Id:{Id} {Name} IP:{NetAddress} Family:{Family}{HelperVersion} Alias:{Alias}{Connect}";
}