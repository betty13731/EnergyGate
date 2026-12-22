using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
using EnergyGate.Common.Enums;
namespace EnergyGate.Core.Domen.Entities;

/// <summary>Заголовок архивного периода; строки расчёта хранятся в arch_tree_schema.</summary>
[Table("archs")]
[Index(nameof(Choice), nameof(Date), IsUnique = true, Name = "choice")]
public class Arch
{
    [Column("choice")]
    public ArchivePeriod Choice { get; set; } = ArchivePeriod.Monthly;

    [Column("datetimestamp")]
    public DateTime Date { get; set; }

    [Column("frozen")]
    public string Frozen { get; set; } = "";

    [Column("datetimestamp_f")]
    public DateTime? DateF { get; set; }
    public virtual ICollection<ArchTreeSchema> ArchTreeSchemas { get; set; } = new List<ArchTreeSchema>();
}
