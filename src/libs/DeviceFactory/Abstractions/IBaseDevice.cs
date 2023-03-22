namespace EnergyGate.DeviceFactory.Abstractions;
using EnergyGate.Common.Options;
public interface IBaseDevice
{
    StatusOptions DeviceStatus { get; }
}
