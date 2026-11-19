using EnergyGate.Common.Abstractions;
using EnergyGate.Common.Options;
using EnergyGate.Common.Enums;

namespace EnergyGate.DeviceFactory.Abstractions.Interfaces;
/// <summary>Определяет подключение к виртуальному порту и чтение данных.</summary>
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

/// <summary>Настраивает параметры соединения перед обменом с устройством.</summary>
public interface IConnectHelper
{
    Task<bool> ModifyConnect(ConnectOptions options);
    Task<bool> TryAuthAsync(TcpOptions? options = null);
}
/// <summary>Определяет вычисление и проверку контрольной суммы кадра.</summary>
public interface ICrc
{
    byte[] GetCrc(byte[] frame);
    bool VerifyCrc(byte[] frame);
}
