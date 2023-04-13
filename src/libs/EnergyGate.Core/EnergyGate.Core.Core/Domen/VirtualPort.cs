using System.ComponentModel.DataAnnotations.Schema;
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using EnergyGate.Common.Enums;
using EnergyGate.Core.Core.Domen.Abstractions;

namespace EnergyGate.Core.Core.Domen;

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
    public string Location { get; set; }
    public int Order { get; set; }
    public TypeVirtualPort TypeVirtualPort { get; set; }
    public int ReqInterval { get; set; } = 15;
    public bool IsPoll { get; set; } = true;

    public virtual ICollection<AccPoint> AccPoints { get; set; }
    public override string ToString() => $"{nameof(VirtualPort)} Id:{Id} {Name} IP:{NetAddress} Type:{TypeVirtualPort}";
}