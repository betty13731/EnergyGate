using EnergyGate.Common.Enums;

namespace EnergyGate.Clients.Common.Models.Steampower;

/// <summary>Общие поля узла дерева для шаблона и рабочего пространства.</summary>
public abstract class NodeModel
{
    public int Id { get; init; }
    public int ParentId { get; set; }
    public DocumentType DocId { get; init; }
    public int Level { get; init; }
    private string name = string.Empty;
    public string Name { get => name; set => name = value; }
    public string ArchivePointName { get; set; } = string.Empty;
    public string Caption { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public ObjectType Type { get; set; }
    private string sign = string.Empty;
    public string Sign { get => sign; set => sign = value; }
    private int typeId;
    public int TypeId { get => typeId; set => typeId = value; }
    private int typeIdT;
    public int TypeIdT { get => typeIdT; set => typeIdT = value; }
    public int DevOrder { get; set; }
    public string Code1C { get; set; } = string.Empty;
    public string Tag { get; set; } = string.Empty;
    public double? Koe { get; set; }
    public List<NodeModel> Children { get; } = new();
    public string TypeLabel => Type.GetDescription();
    public string DisplayName => Type == ObjectType.Point && !string.IsNullOrWhiteSpace(Sign) ? $"{Sign} {Name}" : Name;

}

public class TemplateNodeModel : NodeModel
{
    // Точка шаблона показывает идентификаторы tree_schema и описание прибора одной строкой.
    public string PointInfo => Type == ObjectType.Point ? $"[ID/CA:{(TypeId != 0 ? TypeId : TypeIdT)}/{Address}, {Caption}]" : string.Empty;
    public string SppTemplateSuffix => $"{(!string.IsNullOrWhiteSpace(Sign) ? $", К-т:{Koe}" : string.Empty)}{(!string.IsNullOrWhiteSpace(Code1C) ? $" [{Code1C}]" : string.Empty)}";
    public string SppTemplateDisplayName => $"{Name}{(PointInfo.Length == 0 ? string.Empty : $" {PointInfo}")}{SppTemplateSuffix}";

}

public class WorkspaceNodeModel : NodeModel
{
    // Рабочая модель дополнительно содержит исходные, архивные и расчётные значения.
    public DataType Data { get; set; }
    public string Auto { get; set; } = string.Empty;
    public string ComPort { get; set; } = string.Empty;
    public double? Klf { get; set; }
    public double? Ap1 { get; set; }
    public double? Ap2 { get; set; }
    public double? Ap3 { get; set; }
    public double? ApC { get; set; }
    public double? Cnst { get; set; }
    public double? Calculated { get; set; }
    public double? ReportValue { get; set; }
    public double? SppDetailValue { get; set; }
    public double? SppTotalValue { get; set; }
    public double? TotalValue { get; set; }
    public double? Coefficient { get; set; }
    public double? Accounting { get; set; }
    public double? Ap { get; set; }
    public double? ApP { get; set; }
    public double? ApPPlus { get; set; }
    public double? ApPMinus { get; set; }
    public double? BalP { get; set; }

    public string SppTemplateDisplayName => $"{Name}{(Type == ObjectType.Point ? $" ID/CA:{TypeId}/{Address}, {Caption}" : string.Empty)}{(!string.IsNullOrWhiteSpace(Sign) ? $", К-т:{Koe}" : string.Empty)}{(!string.IsNullOrWhiteSpace(Code1C) ? $" [{Code1C}]" : string.Empty)}";

}
