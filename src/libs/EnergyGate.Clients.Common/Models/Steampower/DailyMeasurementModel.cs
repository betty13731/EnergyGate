using EnergyGate.Common.Enums;

namespace EnergyGate.Clients.Common.Models.Steampower;

/// <summary>Дневная строка расшифровки прибора для вкладки Points.</summary>
public class DailyMeasurementModel
{
    public int DeviceId { get; init; }
    public string Address { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public DataType Data { get; init; }
    public DateTime Date { get; init; }
    public double? StartValue { get; init; }
    public double? EndValue { get; init; }
    public double? ArchiveProfile { get; init; }
    public double? ConstantValue { get; init; }
    public double? Coefficient { get; init; }
    public double? Klf { get; init; }
    public string ComPort { get; init; } = string.Empty;
    public double? PeriodTotal { get; init; }
    public double? MeterConsumption { get; init; }
    public double? KlfConsumption { get; init; }
    public double? Difference { get; init; }
    public double? AccountingValue { get; init; }
    public double? CalculatedConsumption { get; init; }
    public double? ConstantPerHour { get; init; }
    public string DataLabel => Data.GetDescription();
    public string DataShort => Data switch
    {
        DataType.Power => "арх",
        DataType.Energy => "сч",
        _ => string.Empty
    };

}
