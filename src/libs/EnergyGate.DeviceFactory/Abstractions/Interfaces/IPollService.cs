using EnergyGate.DeviceFactory.Abstractions.Interfaces;

namespace EnergyGate.DeviceFactory.Abstractions;
public interface IPollService {
    Task TimeTriggerPool(List<IVirtualPort> virtualPorts, DateTime? pollDate, CancellationToken Cancel = default);
    Task PollInfinite(IEnumerable<IVirtualPort> virtualPorts, CancellationToken Cancel = default);
}
