using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
namespace EnergyGate.Core.Domen.Entities;
/// <summary>Дата опроса приборов.</summary>
[Table("inquirys")]
[Index(nameof(Date),IsUnique =true, Name = "inquiry_date")]
public class Inquiry
{
    [Column("inquiry_datetimestamp")]
    public DateTime Date { get; set; }
}