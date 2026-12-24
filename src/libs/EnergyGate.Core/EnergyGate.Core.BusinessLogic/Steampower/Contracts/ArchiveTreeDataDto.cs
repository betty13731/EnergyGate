using EnergyGate.Common.Enums;

namespace EnergyGate.Core.BusinessLogic.Contracts;

public class ArchiveTreeDataDto
{
    public int Level { get; set; }
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public ObjectType Type { get; set; }
    public int? Parent { get; set; }
    public TreeSign? Sign { get; set; }
    public int? TypeId { get; set; }
    public int? TypeIdT { get; set; }
    public DocumentType DocId { get; set; }
    public double? Koe { get; set; }
    public string? Tag { get; set; }
    public double? ApC { get; set; }
    public string? Fl { get; set; }
    public double? K { get; set; }
    public int? Addr { get; set; }
    public double? Ap { get; set; }
    public double? Cnst { get; set; }
    public double? Klf { get; set; }
    public bool? Auto { get; set; }
    public string? Data { get; set; }
    public double? Ap1 { get; set; }
    public double? Ap2 { get; set; }
    public double? Ap3 { get; set; }
    public double? ApPlus { get; set; }
    public double? ApMinus { get; set; }
    public double? Bal { get; set; }
    public double? ApP { get; set; }
    public double? ApPPlus { get; set; }
    public double? ApPMinus { get; set; }
    public double? BalP { get; set; }
    public string Chart { get; set; } = "N";
    public string? ComPort { get; set; }
    public string? Kod1C { get; set; }
}
