using System.ComponentModel.DataAnnotations.Schema;
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using System.Xml.Linq;
namespace EnergyGate.Domen;

[ Table("errors")]
[Index(nameof(Datetimestamp) , nameof(Device_id), Name = "device_id")]
public class Errors
{
    public int Device_id { get; set; }
    public string? Error_message { get; set; }
    public DateTime Datetimestamp { get; set; }
}