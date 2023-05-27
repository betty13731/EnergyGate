namespace EnergyGate.DeviceFactory.Abstractions.Interfaces;

using EnergyGate.Common.Enums;
using EnergyGate.Common.Options;
public interface IBaseDevice
{
   // event Action<string> DisplayMessage;
   // event Action<string> DisplayError;
    StatusOptions DeviceStatus { get; }
}
public class DeviceStatusArgs:EventArgs
{
    public Unit Device { get; set; }
    public int? Id { get; set; }
    public StatusOptions StatusOptions { get; set; }
}
