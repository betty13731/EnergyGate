using EnergyGate.Core.BusinessLogic.Contracts;

namespace EnergyGate.DeviceFactory.Abstractions.Interfaces;

public interface IVirtualPort : IBaseDevice
{
     event EventHandler PortStatusChanged;
    VirtualPortDto PortDto { get; }
    IVirtualPortConnect Connect { get; }
    Task<bool> Pool(DateTime? energyDate, IEnumerable<(int, DateTime)>? powerDates, CancellationToken Cancel = default);
    IEnumerable<IAccPointDevice>? AccPoints { get; }
    void AddPoints(IEnumerable<IAccPointDevice>? range);
}