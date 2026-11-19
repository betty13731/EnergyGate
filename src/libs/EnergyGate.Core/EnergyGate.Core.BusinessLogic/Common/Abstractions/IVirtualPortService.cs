using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;

namespace EnergyGate.Core.BusinessLogic.Abstractions;

/// <summary>Загружает порты вместе с точками, типами приборов и параметрами.</summary>
public interface IVirtualPortService 
{
    Task<DatabaseAvailabilityDto> CheckAvailabilityAsync(CancellationToken cancellationToken = default);
    Task<IEnumerable<VirtualPortDto>?> GetAllPorts(CancellationToken Cancel = new CancellationToken());
    Task<IReadOnlyList<VirtualPortSummaryDto>> GetPortSummariesAsync(CancellationToken cancellationToken = default);
    IAsyncEnumerable<VirtualPortAvailabilityDto> CheckPortAvailabilityAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PortCounterDto>> GetPortCountersAsync(int portId, CancellationToken cancellationToken = default);
    Task<IEnumerable<VirtualPortDto>?> GetPortsByIp(string ip = "",CancellationToken Cancel = new CancellationToken());
    Task<IEnumerable<VirtualPortDto>?> GetPortsByType(PortsFamily type = PortsFamily.UNKNOWN, CancellationToken Cancel = new CancellationToken());
    Task UpdatePortSchematicCoordinates(int portId, SchematicPortCoordinatesDto coordinates, CancellationToken Cancel = default);
    Task ClearPortSchematicCoordinates(int portId, CancellationToken Cancel = default);
    Task UpdatePoints(IEnumerable<AccPointDto>? range, CancellationToken Cancel = default);
}
