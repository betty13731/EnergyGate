using System.ComponentModel.DataAnnotations.Schema;
using System.ComponentModel.DataAnnotations;
using EnergyGate.Core.Domen.Entities.Abstractions;

namespace EnergyGate.Core.Domen.Entities;
/// <summary>Параметр прибора, обозначенный тегом.</summary>
[Table("params")]
public class Param : IEntity<int>
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }
    [Column("device_id")]
    public int AccPointId { get; set; } = 0;
    public int tag_id { get; set; } = 0;
    public virtual AccPoint AccPoints { get; set; }
}
