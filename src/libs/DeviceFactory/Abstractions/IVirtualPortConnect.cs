using EnergyGate.Options;
namespace EnergyGate.DeviceFactory.Abstractions;

public interface IVirtualPortConnect:IBaseDevice
{
    SerialPortOptions Options { get; }
 //   public void ApplyOptions(SerialPortOptions options);
    Task Connect();
    void Disconnect();
    Task<byte[]?> Read(ICrc crc, byte[]? command, int byteToRead,CancellationToken? token=default);
}
public interface ICrc
{
    byte[] GetCrc(byte[] frame);
    bool VerifyCrc(byte[] frame);
}
