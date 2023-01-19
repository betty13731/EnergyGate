using System.ComponentModel.DataAnnotations.Schema;
using System.ComponentModel.DataAnnotations;
using System.Xml.Linq;
using System;
using Microsoft.EntityFrameworkCore;

namespace EnergyGate.Domen;

[ Table("coms")]
[Index(nameof(Comport), Name = "ComPort")]
public class ComPorts
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }
    public string? Comport { get; set; }
    public string? ComportIp { get; set; }
    public string? Location { get; set;}
    public int Order { get; set;}
}