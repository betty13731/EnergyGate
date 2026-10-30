using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
namespace EnergyGate.Core.Domen.Entities;

/// <summary>Сообщение об ошибке, полученное при опросе прибора.</summary>
[Table("errors")]
[Keyless]
[Index(nameof(Date), nameof(AccPointId), Name = "device_id")]
public class Error
{
    [Column("device_id")]
    public int AccPointId { get; set; }
    [Column("error_message")]
    public string? Message { get; set; }
    [Column("datetimestamp")]
    public DateTime Date { get; set; }
}