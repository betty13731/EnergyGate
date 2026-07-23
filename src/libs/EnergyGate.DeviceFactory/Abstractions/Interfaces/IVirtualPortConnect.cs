using EnergyGate.Common.Abstractions;
using EnergyGate.Common.Options;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;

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

public interface IConnectOptions
{
    
}
public interface ICrc
{
    byte[] GetCrc(byte[] frame);
    bool VerifyCrc(byte[] frame);
}
