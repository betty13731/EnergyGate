using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;

namespace EnergyGate.Core.BusinessLogic.Abstractions;

public interface IVirtualPortSevice {
    Task<IEnumerable<VirtualPortDto>?> GetAllPorts(CancellationToken Cancel = new CancellationToken());
    Task<IEnumerable<VirtualPortDto>?> GetPortsByIp(string ip = "",CancellationToken Cancel = new CancellationToken());
    Task<IEnumerable<VirtualPortDto>?> GetPortsByType(TypeVirtualPort type = TypeVirtualPort.UNKNOWN, CancellationToken Cancel = new CancellationToken());
    Task UpdatePoints(IEnumerable<AccPointDto> range, CancellationToken Cancel = new CancellationToken());
}
