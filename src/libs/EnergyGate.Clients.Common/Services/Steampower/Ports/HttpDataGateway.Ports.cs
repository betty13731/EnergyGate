using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.Domen.Contracts;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;

namespace EnergyGate.Clients.Common.Services;

public partial class HttpDataGateway
{
    public async Task<IReadOnlyList<VirtualPortDto>> GetPortsWithCounterCountsAsync(CancellationToken cancellationToken = default) =>
        await GetJsonAsync<VirtualPortDto[]>("api/ports", cancellationToken);

    public async IAsyncEnumerable<VirtualPortAvailabilityDto> CheckPortAvailabilityAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var ports = await GetJsonAsync<VirtualPortAvailabilityDto[]>("api/ports/availability", cancellationToken);
        foreach (var port in ports)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return port;
        }
    }

    public async Task<IReadOnlyList<PortCounterDto>> GetPortCountersAsync(int portId, CancellationToken cancellationToken = default) =>
        await GetJsonAsync<PortCounterDto[]>($"api/ports/{portId}/counters", cancellationToken);

    public async Task ApplyPortCoordinatesAsync(
        int portId,
        PortCoordinatesAction action,
        SchematicPortCoordinates? coordinates,
        CancellationToken cancellationToken = default)
    {
        var command = new { action = action.ToString(), coordinates };
        using var response = await SendAsync(
            HttpMethod.Put,
            $"api/ports/{portId}/coordinates",
            cancellationToken,
            JsonContent.Create(command));
    }
}
