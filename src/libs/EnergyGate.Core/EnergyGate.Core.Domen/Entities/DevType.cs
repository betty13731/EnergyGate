using System.ComponentModel.DataAnnotations.Schema;
using System.ComponentModel.DataAnnotations;
using EnergyGate.Core.Domen.Entities.Abstractions;

namespace EnergyGate.Core.Domen.Entities;
/// <summary>Тип прибора учёта.</summary>
[Table("dev_type")]
public class DevType : IEntity<int>
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    [Column("ID")]
    public int Id { get; set; }
    public string Name { get; set; }
    public override string ToString() => $"{nameof(DevType)}:{Name}";
}
