using System.ComponentModel.DataAnnotations.Schema;
using System.ComponentModel.DataAnnotations;
using System.IO.Ports;
using EnergyGate.Core.Domen.Entities.Abstractions;
using EnergyGate.Common.Enums;
namespace EnergyGate.Core.Domen.Entities;

/// <summary>Точка учёта с настройками прибора и связью с виртуальным портом.</summary>
[Table("devices")]
public class AccPoint : IEntity<int>
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    [Column("device_id")]
    public int Id { get; set; }
    [Column("Caption")]
    public string Name { get; set; }
    public int Addr { get; set; }
 //   [Column("com_port")]
 //   public string VirtualPortName { get; set; } = "COM0";
    public int Speed { get; set; } = 9600;
    public Parity Parity { get; set; } = Parity.None;
    public string? Password { get; set; } = "000000";
    public float Ktu { get; set; }
    public float Kti { get; set; }
    public bool K_use_db { get; set; } = false;
    public float Klf { get; set; }
    public uint? Order { get; set; }
    public float Cnst { get; set; }
    [Column("var")]
    public int VariantIspoln { get; set; }
    public bool U1 { get; set; } = false;
    public float? K { get; set; }
    public EnergyGate.Common.Enums.DataType Data { get; set; }
    [Column("dev_type")]
    public int DevTypeId { get; set; } = 1;
    public bool Auto { get; set; } = true;
    [Column("stop_dev")]
    public bool IsPoll { get; set; } = false;
    public bool Active { get; set; } = true;
    [Column("devicedatetime")]
    public DateTime? DeviceDate { get; set; }
    [Column("logdatetime")]
    public DateTime? LogDate { get; set; }
    public int? Dev_cnst { get; set; }
    [Column("comId")]
    public int VirtualPortId { get; set; }
    public bool IsHexPass { get; set; }
    [Column("lastpowerdatetime")]
    public DateTime? LastPowerDate { get; set; }

    public virtual DevType DevTypes { get; set; }
    public virtual VirtualPort VirtualPorts { get; set; }
    public virtual List<Param> Params { get; set; }
    public virtual bool IsLinePhaseVoltage => Params.Where(a => a.tag_id.Equals(9)).Any();
    public virtual bool IsInstantValues => Params.Where(a => a.tag_id.Equals(10)).Any();
}
