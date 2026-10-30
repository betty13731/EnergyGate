using EnergyGate.Common.Options;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
namespace EnergyGate.DeviceFactory.Abstractions.Base;

/// <summary>Предоставляет базовое состояние и строковое представление устройства.</summary>
public abstract class BaseDevice : IBaseDevice
{
  //  public event Action<string>? DisplayMessage;
   // public event Action<string>? DisplayError;
    private StatusOptions _deviceStatus = new();
    public StatusOptions DeviceStatus
    {
        get => _deviceStatus;
        protected set
        {
            _deviceStatus = value;
     //       DisplayMessage?.Invoke($"{this}");
        }
    }
    
    public override string ToString() => $"{this} {DeviceStatus}";
}
