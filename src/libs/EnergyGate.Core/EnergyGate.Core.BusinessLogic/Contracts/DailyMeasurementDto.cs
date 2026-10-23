using EnergyGate.Common.Enums;

namespace EnergyGate.Core.BusinessLogic.Contracts;

/// <summary>Расчётные данные прибора за одни сутки выбранного периода.</summary>
public class DailyMeasurementDto
{
    public int DeviceId { get; init; }
    public string Address { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public DataType Data { get; init; }
    public DateTime Date { get; init; }
    public double? StartValue { get; init; }
    public double? EndValue { get; init; }
    public double? PowerValue { get; init; }
    public double? ConstantValue { get; init; }
    public double? Coefficient { get; init; }
    public double? Klf { get; init; }
    public string ComPort { get; init; } = string.Empty;
    public double? PeriodTotal { get; set; }
    // Граничные показания берутся из energy; расход счётчика равен их разности.
    public double? MeterConsumption => StartValue is null || EndValue is null ? null : EndValue - StartValue;
    public double? KlfConsumption => MeterConsumption.HasValue
        ? MeterConsumption.Value * EffectiveKlf
        : null;
    /// <summary>
    /// Сумма часового профиля power за сутки без показаний energy и постоянной составляющей.
    /// </summary>
    public double? ArchiveProfile => Data == DataType.Power ? PowerValue : null;
    public double? Difference
    {
        get
        {
            if (Data != DataType.Power || !KlfConsumption.HasValue || !ArchiveProfile.HasValue) return null;
            var difference = KlfConsumption.Value - ArchiveProfile.Value;
            return difference == 0 ? null : difference;
        }
    }
    public double? AccountingValue => Data switch
    {
        DataType.Power when ArchiveProfile.HasValue || ConstantValue.HasValue
            => ArchiveProfile.GetValueOrDefault() * EffectiveKlf + ConstantValue.GetValueOrDefault(),
        DataType.Energy when MeterConsumption.HasValue
            => MeterConsumption.Value * Klf.GetValueOrDefault(1),
        _ => null
    };
    public double? CalculatedConsumption =>
        AccountingValue.HasValue && Coefficient.HasValue
            ? AccountingValue.Value * Coefficient.Value
            : null;
    public double? ConstantPerHour => Data == DataType.Power && ConstantValue.HasValue
        ? ConstantValue.Value / 24
        : null;

    private double EffectiveKlf => Klf.GetValueOrDefault() == 0 ? 1 : Klf.Value;
    public double? Consumption => MeterConsumption;
    public string DataLabel => Data.GetDescription();
    public string DataShort => Data switch
    {
        DataType.Power => "арх",
        DataType.Energy => "сч",
        _ => string.Empty
    };
}
