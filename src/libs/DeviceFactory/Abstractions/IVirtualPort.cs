namespace EnergyGate.DeviceFactory.Abstractions;

public interface IVirtualPort:IBaseDevice
{
    IVirtualPortConnect Connect { get; }
    Task Pool(CancellationToken cancellation);
}