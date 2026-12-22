using EnergyGate.Common.Enums;
using EnergyGate.Common.Contracts.Http;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace EnergyGate.WebApi.Steampower;

internal static class PortEndpoints
{
    internal static void MapSteampowerPorts(this IEndpointRouteBuilder api)
    {
        api.MapGet("/ports", GetPortsAsync);
        api.MapGet("/ports/availability", GetPortAvailabilityAsync);
        api.MapGet("/ports/{id:int}/counters", GetPortCountersAsync);
        api.MapPut("/ports/{id:int}/coordinates", UpdatePortCoordinatesAsync)
            .Accepts<PortCoordinatesCommandRequest>("application/json");
    }

    private static async Task<IResult> GetPortsAsync(IVirtualPortService service, CancellationToken cancellationToken) =>
        Results.Ok(await service.GetPortsWithCounterCountsAsync(cancellationToken));

    private static async Task<IResult> GetPortAvailabilityAsync(IVirtualPortService service, CancellationToken cancellationToken)
    {
        var availability = new List<VirtualPortAvailabilityDto>();
        await foreach (var item in service.CheckPortAvailabilityAsync(cancellationToken))
            availability.Add(item);
        return Results.Ok(availability);
    }

    private static async Task<IResult> GetPortCountersAsync(int id, IVirtualPortService service, HttpContext httpContext, CancellationToken cancellationToken)
    {
        if (!(await service.GetPortsWithCounterCountsAsync(cancellationToken)).Any(port => port.Id == id))
            return Results.NotFound(new ApiErrorResponse("port_not_found", $"Virtual port {id} was not found.", httpContext.TraceIdentifier));

        return Results.Ok(await service.GetPortCountersAsync(id, cancellationToken));
    }

    private static async Task<IResult> UpdatePortCoordinatesAsync(
        int id,
        HttpRequest request,
        IVirtualPortService service,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        PortCoordinatesCommandRequest? command;
        try
        {
            command = await request.ReadFromJsonAsync<PortCoordinatesCommandRequest>(cancellationToken);
        }
        catch (System.Text.Json.JsonException)
        {
            return InvalidPortCoordinatesCommand(httpContext);
        }

        if (command is null)
            return InvalidPortCoordinatesCommand(httpContext);

        if (!Enum.TryParse<PortCoordinatesAction>(command.Action, ignoreCase: false, out var action)
            || !Enum.IsDefined(action))
            return InvalidPortCoordinatesCommand(httpContext);

        try
        {
            await service.ApplyPortCoordinatesAsync(id, action, command.Coordinates, cancellationToken);
        }
        catch (ArgumentException)
        {
            return Results.BadRequest(new ApiErrorResponse(
                "invalid_port_coordinates_command", "Команда или координаты некорректны.", httpContext.TraceIdentifier));
        }
        catch (KeyNotFoundException)
        {
            return Results.NotFound(new ApiErrorResponse(
                "port_not_found", $"Virtual port {id} was not found.", httpContext.TraceIdentifier));
        }

        return Results.NoContent();
    }

    private static IResult InvalidPortCoordinatesCommand(HttpContext httpContext) =>
        Results.BadRequest(new ApiErrorResponse(
            "invalid_port_coordinates_command",
            "Укажите action SetSchematic с координатами X/Y или ClearSchematic без координат.",
            httpContext.TraceIdentifier));
}
