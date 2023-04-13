namespace EnergyGate.DeviceFactory.Abstractions.Interfaces;

public interface IVirtualPort : IBaseDevice
{
    IVirtualPortConnect Connect { get; }
    Task<bool> Pool(DateTime? energyDate, IEnumerable<(int, DateTime)>? powerDates, CancellationToken Cancel = default);
    IEnumerable<IAccPointDevice>? AccPoints { get; }
    void AddPoints(IEnumerable<IAccPointDevice>? range);
}