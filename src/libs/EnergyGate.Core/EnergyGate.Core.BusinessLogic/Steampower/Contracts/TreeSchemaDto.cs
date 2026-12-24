using EnergyGate.Common.Enums;

namespace EnergyGate.Core.BusinessLogic.Contracts;

/// <summary>Передаёт узел текущей структуры шаблона.</summary>
public class TreeSchemaDto
{
    internal TreeSchemaDto Copy() => (TreeSchemaDto)MemberwiseClone();

    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public ObjectType Type { get; set; } = ObjectType.Object;
    public int? Parent { get; set; }
    public TreeSign Sign { get; set; }
    public int? TypeId { get; set; }
    public int? TypeIdT { get; set; }
    public DocumentType DocId { get; set; } = DocumentType.BalanceTemplate;
    public double? Koe { get; set; }
    public string? Tag { get; set; }
    public bool IsChart { get; set; }
    public string? Kod1C { get; set; }

}
