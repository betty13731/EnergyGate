using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;

namespace EnergyGate.Core.BusinessLogic.Abstractions;

/// <summary>Загружает порты вместе с точками, типами приборов и параметрами.</summary>
public interface IVirtualPortService 
{
    Task<IEnumerable<VirtualPortDto>?> GetAllPorts(CancellationToken Cancel = new CancellationToken());
    Task<IEnumerable<VirtualPortDto>?> GetPortsByIp(string ip = "",CancellationToken Cancel = new CancellationToken());
    Task<IEnumerable<VirtualPortDto>?> GetPortsByType(PortsFamily type = PortsFamily.UNKNOWN, CancellationToken Cancel = new CancellationToken());
    Task UpdatePortCoordinates(int portId, string coordinatesJson, CancellationToken Cancel = default);
    Task UpdatePoints(IEnumerable<AccPointDto>? range, CancellationToken Cancel = default);
}
