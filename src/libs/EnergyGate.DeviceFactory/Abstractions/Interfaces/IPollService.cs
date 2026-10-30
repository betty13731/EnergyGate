using EnergyGate.Common.Enums;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;

namespace EnergyGate.DeviceFactory.Abstractions;
/// <summary>Запускает опрос приборов на виртуальных портах.</summary>
public interface IPollService {
    Task Poll(IEnumerable<IVirtualPort> virtualPorts, DateTime? pollDate, Intervals interval = Intervals.Cycled, CancellationToken Cancel = default);
    Task<List<IVirtualPort>> GetPorts(PortsFamily family, CancellationToken Cancel = default);
}
