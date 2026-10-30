using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
namespace EnergyGate.Core.Domen.Entities;

/// <summary>Запись измерений мощности прибора за интервал опроса.</summary>
[Table("power")]
[Keyless]
[Index(nameof(AccPointId), nameof(Date), Name = "device_id")]
public class Power
{
    [Column("device_id")]
    public int AccPointId { get; set; }
    [Column("datetimestamp")]
    public DateTime Date { get; set; }
    [Column("pi")]
    public int Tintegr { get; set; } = 30;
    [Column("bad")]
    public bool IsBad { get; set; } = false;
    [Column("ap")]
    public double Ap { get; set; }
    [Column("an")]
    public double An { get; set; }
    [Column("rp")]
    public double Rp { get; set; }
    [Column("auto")]
    public bool Auto { get; set; } = true;
    [Column("rn")]
    public double Rn { get; set; }
}