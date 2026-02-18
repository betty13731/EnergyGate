using EnergyGate.Common.Abstractions;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
namespace EnergyGate.DeviceFactory.Abstractions.Interfaces;

public interface IVirtualPort : IBaseDevice
{
    PortsFamily Family { get; }
    Intervals ReqInterval { get; }
    IVirtualPortConnect Connect { get; }
    Task<Status> Poll(DateTime? energyDate, IEnumerable<(int, DateTime)>? powerDates, CancellationToken Cancel = default);
    IEnumerable<IAccPointDevice>? AccPoints { get; }
    void AddPoints(IEnumerable<IAccPointDevice>? range);
}