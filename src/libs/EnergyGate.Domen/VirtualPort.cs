using System.ComponentModel.DataAnnotations.Schema;
using System.ComponentModel.DataAnnotations;
using System.Xml.Linq;
using System;
using Microsoft.EntityFrameworkCore;

namespace EnergyGate.Domen;
public enum TypeVirtualPort
{
    UNKNOWN,
    MOXA,
    USR
}
[Table("coms")]
[Index(nameof(Name), Name = "ComPort")]
public class VirtualPort
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }
    [Column("Comport")]
    public string Name { get; set; }
    [Column("ComportIp")]
    public string NetAddress { get; set; }
    public string Location { get; set;}
    public int Order { get; set;}
    public TypeVirtualPort TypeVirtualPort { get; set;}
    public int ReqInterval { get; set; } = 15;
    public virtual ICollection<AccPoint> AccPoints { get; set; }
    public override string ToString()
    {
        return $"{nameof(VirtualPort)} Id:{Id} {Name} IP:{NetAddress} Type:{TypeVirtualPort}";
    }
}