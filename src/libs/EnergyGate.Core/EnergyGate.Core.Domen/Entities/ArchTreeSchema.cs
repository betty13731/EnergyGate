using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
using EnergyGate.Core.Domen.Entities.Abstractions;
using EnergyGate.Common.Enums;
namespace EnergyGate.Core.Domen.Entities;

/// <summary>Снимок узла рабочего дерева с показаниями и расчётными полями за период.</summary>
[Table("arch_tree_schema")]
[Index(nameof(Id),nameof(Date),nameof(Choice),IsUnique = true,Name ="arch_tree")]
public class ArchTreeSchema
{
    [Column("id")]
    public int Id { get; set; }

    [Column("name")]
    public string Name { get; set; } = string.Empty;

    [Column("type")]
    public ObjectType Type { get; set; }

    [Column("parent")]
    public int? Parent { get; set; }

    [Column("sign")]
    public TreeSign? Sign { get; set; }

    [Column("type_id")]
    public int? TypeId { get; set; }

    [Column("doc_id")]
    public DocumentType DocId { get; set; }

    [Column("koe")]
    public double? Koe { get; set; }

    [Column("tag")]
    public string? Tag { get; set; }

    [Column("choice")]
    public ArchivePeriod Choice { get; set; } = ArchivePeriod.Monthly;

    [Column("datetimestamp")]
    public DateTime Date { get; set; }

    [Column("ap_c")]
    public double? ApC { get; set; }

    [Column("fl")]
    public string? Fl { get; set; }

    [Column("k")]
    public double? K { get; set; }

    [Column("addr")]
    public int? Addr { get; set; }

    [Column("ap")]
    public double? Ap { get; set; }

    [Column("cnst")]
    public double? Cnst { get; set; }

    [Column("klf")]
    public double? Klf { get; set; }

    [Column("auto")]
    public bool? Auto { get; set; }

    [Column("data")]
    public string? Data { get; set; }

    [Column("ap1")]
    public double? Ap1 { get; set; }

    [Column("ap2")]
    public double? Ap2 { get; set; }

    [Column("ap+")]
    public double? ApPlus { get; set; }

    [Column("ap-")]
    public double? ApMinus { get; set; }

    [Column("bal")]
    public double? Bal { get; set; }

    [Column("ap_p")]
    public double? ApP { get; set; }

    [Column("ap_p+")]
    public double? ApPPlus { get; set; }

    [Column("ap_p-")]
    public double? ApPMinus { get; set; }

    [Column("bal_p")]
    public double? BalP { get; set; }

    [Column("chart")]
    public string Chart { get; set; } = "N";

    [Column("ap3")]
    public double? Ap3 { get; set; }

    [Column("type_id_t")]
    public int? TypeIdT { get; set; }

    [Column("com_port")]
    public string? ComPort { get; set; }

    [Column("kod_1c")]
    public string? Kod1C { get; set; }

    // Navigation properties

    public virtual ArchTreeSchema? ParentNode { get; set; }
    public virtual ICollection<ArchTreeSchema> Children { get; set; } = new List<ArchTreeSchema>();

    public virtual Arch? Archive { get; set; }
}
