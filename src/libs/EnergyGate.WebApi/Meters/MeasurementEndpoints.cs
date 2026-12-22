using EnergyGate.Common.Contracts.Http;
using EnergyGate.Core.BusinessLogic.Abstractions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace EnergyGate.WebApi.Meters;

internal static class MeasurementEndpoints
{
    internal static void MapMeasurements(this IEndpointRouteBuilder api)
    {
        api.MapGet("/measurements/energy", GetEnergyReadingsAsync);
        api.MapGet("/measurements/power", GetPowerReadingsAsync);
    }

    private static async Task<IResult> GetEnergyReadingsAsync(
        HttpRequest request, IPointDataService service, CancellationToken cancellationToken) =>
        await GetReadingsAsync(request, service.GetEnergyReadingsAsync, cancellationToken) is { } readings
            ? Results.Ok(readings)
            : Results.BadRequest(new ApiErrorResponse("invalid_query", "Укажите accPointIds, корректные fromInclusive и toExclusive, где fromInclusive меньше toExclusive.", request.HttpContext.TraceIdentifier));

    private static async Task<IResult> GetPowerReadingsAsync(
        HttpRequest request, IPointDataService service, CancellationToken cancellationToken) =>
        await GetReadingsAsync(request, service.GetPowerReadingsAsync, cancellationToken) is { } readings
            ? Results.Ok(readings)
            : Results.BadRequest(new ApiErrorResponse("invalid_query", "Укажите accPointIds, корректные fromInclusive и toExclusive, где fromInclusive меньше toExclusive.", request.HttpContext.TraceIdentifier));

    private static async Task<IReadOnlyList<T>?> GetReadingsAsync<T>(
        HttpRequest request,
        Func<IReadOnlyCollection<int>, DateTime, DateTime, CancellationToken, Task<IReadOnlyList<T>>> getReadings,
        CancellationToken cancellationToken)
    {
        var ids = request.Query["accPointIds"].ToString().Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(value => int.TryParse(value, out var id) ? id : 0).ToArray();
        if (ids.Length == 0 || ids.Any(id => id <= 0)
            || !DateTime.TryParse(request.Query["fromInclusive"], out var from)
            || !DateTime.TryParse(request.Query["toExclusive"], out var to)
            || from >= to)
            return null;
        return await getReadings(ids, from, to, cancellationToken);
    }
}
