namespace EnergyGate.DeviceFactory.Abstractions;

public interface IVirtualPort:IBaseDevice
{
    public IVirtualPortConnect Connect { get; }
    public Task Pool(CancellationToken cancellation);
}