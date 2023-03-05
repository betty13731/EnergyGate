using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EnergyGate.Domen;
[Table("dev_type")]
public class DevType
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }
    [Column("Name")]
    public string Type { get; set; }
    public virtual ICollection<AccPoint> AccPoints { get; set; }
    public override string ToString() {
        return $"{nameof(DevType)}:{Type}";
    }
}
