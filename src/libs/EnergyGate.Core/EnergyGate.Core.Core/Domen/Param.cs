using System.ComponentModel.DataAnnotations.Schema;
using System.ComponentModel.DataAnnotations;
using EnergyGate.Core.Core.Domen.Abstractions;

namespace EnergyGate.Core.Core.Domen;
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
