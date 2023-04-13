using System.ComponentModel.DataAnnotations.Schema;
using System.ComponentModel.DataAnnotations;
using EnergyGate.Core.Core.Domen.Abstractions;

namespace EnergyGate.Core.Core.Domen;
[Table("dev_type")]
public class DevType : IEntity<int>
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    [Column("ID")]
    public int Id { get; set; }
    public string Name { get; set; }
  //  public virtual ICollection<AccPoint> AccPoints { get; set; }
    public override string ToString() => $"{nameof(DevType)}:{Name}";
}
