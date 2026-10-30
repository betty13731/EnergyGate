namespace EnergyGate.Core.BusinessLogic.Contracts;

using EnergyGate.Common.Enums;

/// <summary>Передаёт снимок узла расчётного дерева за архивный период.</summary>
public class ArchTreeSchemaDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public ObjectType Type { get; set; }
    public int? Parent { get; set; }
    public string? Sign { get; set; }
    public int? TypeId { get; set; }
    public DocumentType DocId { get; set; }
    public double? Koe { get; set; }
    public string? Tag { get; set; }
    public ArchivePeriod Choice { get; set; } = ArchivePeriod.Monthly;
    public DateTime Date { get; set; }
    public double? ApC { get; set; }
    public string? Fl { get; set; }
    public double? K { get; set; }
    public int? Addr { get; set; }
    public double? Ap { get; set; }
    public double? Cnst { get; set; }
    public double? Klf { get; set; }
    public bool? Auto { get; set; }
    public DataType Data { get; set; }
    public double? Ap1 { get; set; }
    public double? Ap2 { get; set; }
    public double? ApPlus { get; set; }
    public double? ApMinus { get; set; }
    public double? Bal { get; set; }
    public double? ApP { get; set; }
    public double? ApPPlus { get; set; }
    public double? ApPMinus { get; set; }
    public double? BalP { get; set; }
    public string Chart { get; set; } = "N";
    public double? Ap3 { get; set; }
    public int? TypeIdT { get; set; }
    public string? ComPort { get; set; }
    public string? Kod1C { get; set; }

    public virtual TreeSchemaDto? Node { get; set; }
    public virtual ArchTreeSchemaDto? ParentNode { get; set; }
    public virtual ICollection<ArchTreeSchemaDto> Children { get; set; } = new List<ArchTreeSchemaDto>();
    public virtual ArchDto? Archive { get; set; }
}
