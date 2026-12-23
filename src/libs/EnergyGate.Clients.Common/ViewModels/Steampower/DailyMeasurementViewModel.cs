using CommunityToolkit.Mvvm.ComponentModel;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;

namespace EnergyGate.Clients.Common.ViewModels.Steampower;

/// <summary>Предоставляет данные суточной расшифровки для привязок UI.</summary>
public class DailyMeasurementViewModel(DailyMeasurementDto model) : ViewModelBase
{
    public DailyMeasurementDto Model { get; } = model;
    public int DeviceId => Model.DeviceId;
    public string Address => Model.Address;
    public string Name => Model.Name;
    public DataType Data => Model.Data;
    public DateTime Date => Model.Date;
    public double? StartValue => Model.StartValue;
    public double? EndValue => Model.EndValue;
    public double? ArchiveProfile => Model.ArchiveProfile;
    public double? ConstantValue => Model.ConstantValue;
    public double? Coefficient => Model.Coefficient;
    public double? Klf => Model.Klf;
    public string ComPort => Model.ComPort;
    public double? PeriodTotal => Model.PeriodTotal;
    public double? MeterConsumption => Model.MeterConsumption;
    public double? KlfConsumption => Model.KlfConsumption;
    public double? Difference => Model.Difference;
    public double? AccountingValue => Model.AccountingValue;
    public double? CalculatedConsumption => Model.CalculatedConsumption;
    public double? ConstantPerHour => Model.ConstantPerHour;
    public string DataLabel => Model.DataLabel;
    public string DataShort => Model.DataShort;
}
