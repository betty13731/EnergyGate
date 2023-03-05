using System.ComponentModel.DataAnnotations.Schema;
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
namespace EnergyGate.Domen;

[Table("errors")]
[Keyless]
[Index(nameof(ErrorDate) , nameof(AccPointId), Name = "device_id")]
public class Error
{
    [Column("device_id")]
    public int AccPointId { get; set; }
    [Column("error_message")]
    public string? Message { get; set; }
    [Column("datetimestamp")]
    public DateTime ErrorDate { get; set; }
}