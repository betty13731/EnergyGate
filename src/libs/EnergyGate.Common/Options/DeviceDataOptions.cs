using EnergyGate.Common.Enums;

namespace EnergyGate.Common.Options;

/// <summary>Выбирает способ доступа клиента опроса к данным устройств.</summary>
public class DeviceDataOptions
{
    public DeviceDataMode Mode { get; set; } = DeviceDataMode.Direct;
}
