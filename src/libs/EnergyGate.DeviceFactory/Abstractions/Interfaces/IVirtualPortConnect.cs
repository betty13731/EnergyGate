using EnergyGate.Common.Options;

namespace EnergyGate.DeviceFactory.Abstractions.Interfaces;
public interface IVirtualPortConnect : IBaseDevice
{
    SerialPortOptions Options { get; }
    Task Connect();
    void Disconnect();
    Task<byte[]?> Read(ICrc crc, byte[]? command, int byteToRead, CancellationToken? Cancel = default);
}
public interface ICrc
{
    byte[] GetCrc(byte[] frame);
    bool VerifyCrc(byte[] frame);
}
