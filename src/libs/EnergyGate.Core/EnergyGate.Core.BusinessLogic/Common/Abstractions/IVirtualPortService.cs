using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.Domen.Contracts;

namespace EnergyGate.Core.BusinessLogic.Abstractions;

/// <summary>Загружает порты вместе с точками, типами приборов и параметрами.</summary>
public interface IVirtualPortService 
{
    Task<IEnumerable<VirtualPortDto>?> GetAllPorts(CancellationToken Cancel = new CancellationToken());
    Task<IReadOnlyList<VirtualPortDto>> GetPortsWithCounterCountsAsync(CancellationToken cancellationToken = default);
    IAsyncEnumerable<VirtualPortAvailabilityDto> CheckPortAvailabilityAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PortCounterDto>> GetPortCountersAsync(int portId, CancellationToken cancellationToken = default);
    Task ApplyPortCoordinatesAsync(int portId, PortCoordinatesAction action, SchematicPortCoordinates? coordinates, CancellationToken cancellationToken = default);
    Task UpdatePoints(IEnumerable<AccPointDto>? range, CancellationToken Cancel = default);
}
