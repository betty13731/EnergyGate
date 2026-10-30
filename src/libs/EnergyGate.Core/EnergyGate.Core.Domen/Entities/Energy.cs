using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
namespace EnergyGate.Core.Domen.Entities;
//[Table("energy_copy")]
/// <summary>Запись показаний энергии прибора за момент опроса.</summary>
[Table("energy")]
//[Keyless]
[Index(nameof(AccPointId), nameof(Date),IsUnique =true, Name = "device_id")]
public class Energy 
{
    [Column("datetimestamp")]
    public DateTime PollDate { get; set; }
    [Column("inquiry_datetimestamp")]
    public DateTime Date { get; set; }
    [Column("device_id")]
    public int AccPointId { get; set; }
    [Column("ap")]
    public double Ap { get; set; }
    [Column("an")]
    public double An { get; set; }
    [Column("rp")]
    public double Rp { get; set; }
    [Column("rn")]
    public double Rn { get; set; }
}