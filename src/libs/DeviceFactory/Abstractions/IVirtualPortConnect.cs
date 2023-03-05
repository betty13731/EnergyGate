using EnergyGate.Options;

namespace EnergyGate.DeviceFactory.Abstractions;

public interface IVirtualPortConnect:IBaseDevice
{
    public SerialPortOptions Options { get; }
    public void ApplyOptions(SerialPortOptions options);
    public void Connect();
    public void Disconnect();
    public byte[] Read(ICrc crc, byte[] command, int byteToRead);
}
public interface ICrc
{
    public byte[] GetCrc(byte[] frame);

    public bool VerifyCrc(byte[] frame);
}
