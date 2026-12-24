using System.ComponentModel.DataAnnotations.Schema;
using EnergyGate.Core.Domen.Entities.Abstractions;
using EnergyGate.Common.Enums;
namespace EnergyGate.Core.Domen.Entities;

/// <summary>Текущая структура шаблонов до формирования архивного снимка.</summary>
[Table("tree_schema")]
public class TreeSchema : IEntity<int>
{
    [Column("id")]
    public int Id { get; set; }

    [Column("name")]
    public string Name { get; set; } = string.Empty;

    [Column("type")]
    public ObjectType Type { get; set; } = ObjectType.Object;

    [Column("parent")]
    public int? Parent { get; set; }

    [Column("sign")]
    public TreeSign? Sign { get; set; }

    [Column("type_id")]
    public int? TypeId { get; set; }

    [Column("type_id_t")]
    public int? TypeIdT { get; set; }

    [Column("doc_id")]
    public DocumentType DocId { get; set; } = DocumentType.BalanceTemplate;

    [Column("koe")]
    public double? Koe { get; set; }

    [Column("tag")]
    public string? Tag { get; set; }

    [Column("chart")]
    public bool IsChart { get; set; } = false;

    [Column("kod_1c")]
    public string? Kod1C { get; set; }

    // Navigation properties
    public virtual TreeSchema? ParentNode { get; set; }
    public virtual ICollection<TreeSchema> Children { get; set; } = new List<TreeSchema>();
}
