using EnergyGate.Common.Enums;

namespace EnergyGate.Core.BusinessLogic.Contracts;

/// <summary>Содержит данные для изменения узла структуры шаблона.</summary>
public class UpdateTreeSchemaDto
{
    public DocumentType DocId { get; init; }
    public int Id { get; init; }
    public int ParentId { get; init; }
    public string Name { get; init; } = string.Empty;
    public ObjectType Type { get; init; }
    public TreeSign Sign { get; init; }
    public int? TypeId { get; init; }
    public int? TypeIdT { get; init; }
    public double? Koe { get; init; }
    public string? Tag { get; init; }
    public bool IsChart { get; init; }
    public string? Kod1C { get; init; }
}
