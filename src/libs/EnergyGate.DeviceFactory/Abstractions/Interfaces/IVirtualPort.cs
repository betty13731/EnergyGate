using EnergyGate.Common.Enums;

namespace EnergyGate.DeviceFactory.Abstractions.Interfaces;

public interface IVirtualPort : IBaseDevice
{
    PortsFamily Family { get; }
    int ReqInterval { get; }
    IVirtualPortConnect Connect { get; }
    Task<bool> Poll(DateTime? energyDate, IEnumerable<(int, DateTime)>? powerDates, CancellationToken Cancel = default);
    IEnumerable<IAccPointDevice>? AccPoints { get; }
    void AddPoints(IEnumerable<IAccPointDevice>? range);
}