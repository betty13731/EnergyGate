using EnergyGate.DeviceFactory.Abstractions.Interfaces;

namespace EnergyGate.DeviceFactory.Abstractions;
public interface IPollService {
    Task Poll(IEnumerable<IVirtualPort> virtualPorts, DateTime? pollDate, int interval = -1, CancellationToken Cancel = default);
}
