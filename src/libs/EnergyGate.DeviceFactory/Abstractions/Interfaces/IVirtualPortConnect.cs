using EnergyGate.Common.Abstractions;
using EnergyGate.Common.Options;
using EnergyGate.Common.Enums;

namespace EnergyGate.DeviceFactory.Abstractions.Interfaces;
public interface IVirtualPortConnect
{
    ObjectStatus UnitStatus { get; }
    ConnectOptions Options { get; }

    Task Connect();
    void Disconnect();
    Task<byte[]?> Read(ICrc crc, byte[]? command, int byteToRead, CancellationToken? Cancel = default);
    Task<Status> CheckStatus();
    Status GetStatus();

}

public interface IConnectHelper
{
    Task<bool> ModifyConnect(ConnectOptions options);
}
public interface ICrc
{
    byte[] GetCrc(byte[] frame);
    bool VerifyCrc(byte[] frame);
}
