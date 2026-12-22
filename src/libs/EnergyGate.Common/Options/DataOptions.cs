using EnergyGate.Common.Enums;

namespace EnergyGate.Common.Options;

/// <summary>Выбирает способ доступа клиента к данным устройств и Steampower.</summary>
public class DataOptions
{
    public DataMode Mode { get; set; } = DataMode.Direct;
}
