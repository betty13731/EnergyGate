namespace EnergyGate.DeviceFactory.Abstractions.Interfaces;

using EnergyGate.Common.Enums;
using EnergyGate.Common.Options;
public interface IBaseDevice
{
   // event Action<string> DisplayMessage;
   // event Action<string> DisplayError;
    StatusOptions DeviceStatus { get; }
}

