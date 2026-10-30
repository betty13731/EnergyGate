using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
namespace EnergyGate.Core.Domen.Entities;
/// <summary>Измерение напряжения прибора.</summary>
[Table("u1")]
[Index(nameof(AccPointId), nameof(Date),IsUnique =true, Name = "device_id")]
public class Voltage 
{
    [Column("datetimestamp")]
    public DateTime Date { get; set; }
    [Column("device_id")]
    public int AccPointId { get; set; }
    [Column("u1")]
    public double Value { get; set; }
}