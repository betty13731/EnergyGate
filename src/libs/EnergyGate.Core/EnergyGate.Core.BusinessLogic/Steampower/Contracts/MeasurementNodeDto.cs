using EnergyGate.Common.Enums;
using System.Text.Json.Serialization;

namespace EnergyGate.Core.BusinessLogic.Contracts;

/// <summary>Плоский узел расчётного дерева, передаваемый внутри бизнес-слоя.</summary>
public class MeasurementNodeDto
{
    public int Id { get; init; }
    public int ParentId { get; set; }
    public DocumentType DocId { get; set; }
    public int Level { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ArchivePointName { get; set; } = string.Empty;
    public string Caption { get; set; } = string.Empty;
    public ObjectType Type { get; init; }
    public string Address { get; set; } = string.Empty;
    private string sign = string.Empty;
    private TreeSign signValue;
    [JsonIgnore]
    public string Sign
    {
        get => sign;
        set
        {
            sign = value ?? string.Empty;
            signValue = sign.ToTreeSign();
        }
    }
    [JsonPropertyName("Sign")]
    public TreeSign SignValue
    {
        get => signValue;
        set
        {
            signValue = value;
            sign = value.ToDisplaySign();
        }
    }
    public int TypeId { get; set; }
    public int TypeIdT { get; set; }
    public int DevOrder { get; set; }
    public string Code1C { get; init; } = string.Empty;
    public DataType Data { get; set; }
    public string Auto { get; set; } = string.Empty;
    public string ComPort { get; set; } = string.Empty;
    public string Tag { get; set; } = string.Empty;
    public double? Koe { get; set; }
    public double? Ap { get; set; }
    public double? ApP { get; set; }
    public double? ApPPlus { get; set; }
    public double? ApPMinus { get; set; }
    public double? BalP { get; set; }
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
    public List<MeasurementNodeDto> Children { get; } = new();
    public string TypeLabel => Type.GetDescription();
    public string DisplayName => Type == ObjectType.Point && !string.IsNullOrWhiteSpace(Sign) ? $"{Sign} {Name}" : Name;
}
