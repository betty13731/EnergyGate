using EnergyGate.Common.Enums;

namespace EnergyGate.Common.Options;

/// <summary>Выбирает способ доступа клиента к данным устройств и Steampower.</summary>
public class DeviceDataOptions
{
    public DeviceDataMode Mode { get; set; } = DeviceDataMode.Direct;
}
