using EnergyGate.Common.Options;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Services;
using EnergyGate.Core.BusinessLogic.Extensions;
using EnergyGate.Core.DataAccess.Context;
using EnergyGate.Web.Contracts.Common;
using EnergyGate.Web.Contracts.Metering;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore.Storage;
using System.Data.Common;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;

namespace EnergyGate.WebApi;

public static class EnergyGateApiEndpointExtensions
{
    public static IEndpointRouteBuilder MapEnergyGateApi(this IEndpointRouteBuilder endpoints)
    {
        var api = endpoints.MapGroup("/api").AddEndpointFilter(async (context, next) =>
        {
            try
            {
                return await next(context);
            }
            catch (OperationCanceledException) when (context.HttpContext.RequestAborted.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                var isDatabaseError = IsDatabaseError(exception);
                var logger = context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
                    .CreateLogger("EnergyGateApi");
                logger.LogError(exception, "Request {Path} failed with trace id {TraceId}.",
                    context.HttpContext.Request.Path, context.HttpContext.TraceIdentifier);

                return Results.Json(
                    new ApiErrorResponse(
                        isDatabaseError ? "database_unavailable" : "internal_server_error",
                        isDatabaseError ? "База данных недоступна." : "Внутренняя ошибка сервера.",
                        context.HttpContext.TraceIdentifier),
                    statusCode: isDatabaseError
                        ? StatusCodes.Status503ServiceUnavailable
                        : StatusCodes.Status500InternalServerError);
            }
        });

        api.MapGet("/health", () => (IResult)
            Results.Ok(new HealthResponse("ok", "EnergyGate.WebService", DateTimeOffset.UtcNow)));

        api.MapGet("/database/availability", CheckDatabaseAvailabilityAsync);
        api.MapGet("/ports", GetPortsAsync);
        api.MapGet("/ports/{id:int}", GetPortAsync);
        api.MapGet("/ports/availability", GetPortAvailabilityAsync);
        api.MapGet("/ports/{id:int}/counters", GetPortCountersAsync);
        api.MapGet("/measurements/energy", GetEnergyReadingsAsync);
        api.MapGet("/measurements/power", GetPowerReadingsAsync);
        api.MapGet("/device-polling/configuration", GetPollingConfigurationAsync);
        api.MapGet("/device-polling/last-power-dates", GetLastPowerDatesAsync);
        api.MapPost("/device-polling/batches", SavePollingBatchAsync);
        return endpoints;
    }

    private static bool IsDatabaseError(Exception exception) =>
        exception is DbException or RetryLimitExceededException
        || exception.InnerException is not null && IsDatabaseError(exception.InnerException);

    private static async Task<IResult> GetPortsAsync(IVirtualPortService service, CancellationToken cancellationToken) =>
        Results.Ok((await service.GetPortsWithCounterCountsAsync(cancellationToken)).Select(MapPort));

    private static async Task<IResult> GetPortAsync(int id, IVirtualPortService service, HttpContext httpContext, CancellationToken cancellationToken)
    {
        var port = (await service.GetPortsWithCounterCountsAsync(cancellationToken)).FirstOrDefault(item => item.Id == id);
        return port is null
            ? Results.NotFound(new ApiErrorResponse("port_not_found", $"Virtual port {id} was not found.", httpContext.TraceIdentifier))
            : Results.Ok(MapPort(port));
    }

    private static async Task<IResult> GetPollingConfigurationAsync(IVirtualPortService service, CancellationToken cancellationToken)
    {
        var ports = await service.GetAllPorts(cancellationToken) ?? [];
        return Results.Ok(ports.Select(MapPort));
    }

    private static async Task<IResult> GetPortAvailabilityAsync(IVirtualPortService service, CancellationToken cancellationToken)
    {
        var availability = new List<PortAvailabilityDto>();
        await foreach (var item in service.CheckPortAvailabilityAsync(cancellationToken))
            availability.Add(new PortAvailabilityDto(item.PortId, item.Status.ToString()));
        return Results.Ok(availability);
    }

    private static async Task<IResult> GetPortCountersAsync(int id, IVirtualPortService service, HttpContext httpContext, CancellationToken cancellationToken)
    {
        if (!(await service.GetPortsWithCounterCountsAsync(cancellationToken)).Any(port => port.Id == id))
            return Results.NotFound(new ApiErrorResponse("port_not_found", $"Virtual port {id} was not found.", httpContext.TraceIdentifier));

        return Results.Ok((await service.GetPortCountersAsync(id, cancellationToken))
            .Select(counter => new EnergyGate.Web.Contracts.Metering.PortCounterDto(counter.Id, counter.Name, counter.Address, counter.Active)));
    }

    private static async Task<IResult> GetEnergyReadingsAsync(
        HttpRequest request, IPointDataService service, CancellationToken cancellationToken) =>
        await GetReadingsAsync(request, service.GetEnergyReadingsAsync, cancellationToken) is { } readings
            ? Results.Ok(readings.Select(item => new EnergyGate.Web.Contracts.Metering.EnergyReadingDto(item.AccPointId, item.Date, item.Ap)))
            : Results.BadRequest(new ApiErrorResponse("invalid_query", "Укажите accPointIds, корректные fromInclusive и toExclusive, где fromInclusive меньше toExclusive.", request.HttpContext.TraceIdentifier));

    private static async Task<IResult> GetPowerReadingsAsync(
        HttpRequest request, IPointDataService service, CancellationToken cancellationToken) =>
        await GetReadingsAsync(request, service.GetPowerReadingsAsync, cancellationToken) is { } readings
            ? Results.Ok(readings.Select(item => new EnergyGate.Web.Contracts.Metering.PowerReadingDto(item.AccPointId, item.Date, item.Ap)))
            : Results.BadRequest(new ApiErrorResponse("invalid_query", "Укажите accPointIds, корректные fromInclusive и toExclusive, где fromInclusive меньше toExclusive.", request.HttpContext.TraceIdentifier));

    private static async Task<IResult> GetLastPowerDatesAsync(IPointDataService service, CancellationToken cancellationToken)
    {
        var dates = await service.GetLastPowerDates(cancellationToken);
        return Results.Ok(dates.Select(item => new LastPowerDateDto(item.id, item.date)));
    }

    private static async Task<IResult> SavePollingBatchAsync(
        HttpRequest request,
        IPointDataService service,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        DevicePollingBatchDto? batch;
        try
        {
            batch = await request.ReadFromJsonAsync<DevicePollingBatchDto>(cancellationToken);
        }
        catch (System.Text.Json.JsonException)
        {
            return Results.BadRequest(new ApiErrorResponse("invalid_polling_batch", "Тело запроса должно содержать корректный JSON polling-пакет.", httpContext.TraceIdentifier));
        }

        if (batch is null || batch.BatchId == Guid.Empty || batch.Results is null)
            return Results.BadRequest(new ApiErrorResponse("invalid_polling_batch", "BatchId и Results обязательны.", httpContext.TraceIdentifier));

        IDbCommandContext[] commands;
        try
        {
            commands = batch.Results.Select(ToDbCommand).ToArray();
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or KeyNotFoundException)
        {
            return Results.BadRequest(new ApiErrorResponse("invalid_polling_batch", exception.Message, httpContext.TraceIdentifier));
        }

        try
        {
            await service.ExecuteBatchCommand(commands, cancellationToken);
            return Results.Ok(new DevicePollingBatchAcknowledgementDto(batch.BatchId, true, commands.Length));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return Results.Json(
                new ApiErrorResponse("polling_batch_failed", exception.Message, httpContext.TraceIdentifier),
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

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

    private static IDbCommandContext ToDbCommand(DevicePollingResultDto result)
    {
        var type = result.CommandType switch
        {
            PollingCommandType.UpdateInstant => DbCommandType.UpdateInstant,
            PollingCommandType.InsertEnergy => DbCommandType.InsertEnergy,
            PollingCommandType.InsertVoltage => DbCommandType.InsertVoltage,
            PollingCommandType.InsertError => DbCommandType.InsertError,
            PollingCommandType.InsertPower => DbCommandType.InsertPower,
            PollingCommandType.InsertInquiry => DbCommandType.InsertInquiry,
            PollingCommandType.PowerHistorySproc => DbCommandType.PowerHistorySproc,
            _ => throw new ArgumentOutOfRangeException(nameof(result.CommandType))
        };
        if (result.Parameters.ValueKind != System.Text.Json.JsonValueKind.Object)
            throw new ArgumentException("Polling command parameters must be a JSON object.");

        var values = new Dictionary<string, object>();
        foreach (var property in result.Parameters.EnumerateObject())
        {
            values.Add(property.Name, property.Value.ValueKind switch
            {
                System.Text.Json.JsonValueKind.String when property.Name == "@date" => property.Value.GetDateTime(),
                System.Text.Json.JsonValueKind.String => property.Value.GetString()!,
                System.Text.Json.JsonValueKind.Number when property.Value.TryGetInt32(out var integer) => integer,
                System.Text.Json.JsonValueKind.Number => property.Value.GetDouble(),
                System.Text.Json.JsonValueKind.True => true,
                System.Text.Json.JsonValueKind.False => false,
                System.Text.Json.JsonValueKind.Null => DBNull.Value,
                _ => throw new ArgumentException($"Unsupported JSON value for polling parameter '{property.Name}'.")
            });
        }
        return new DbCommandContext(type, values);
    }

    private static EnergyGate.Web.Contracts.Metering.VirtualPortDto MapPort(EnergyGate.Core.BusinessLogic.Contracts.VirtualPortDto port) =>
        new(
            port.Id, port.Name, port.NetAddress,
            port.Coordinates is null ? null : new PortCoordinatesDto(port.Coordinates.Schematic is null ? null : new PortSchematicCoordinatesDto(port.Coordinates.Schematic.X, port.Coordinates.Schematic.Y)),
            port.Location, port.Order, port.Family.ToString(), port.ReqInterval,
            new PortAliasDto(port.Alias.Alias, port.Alias.Alias1),
            port.Api is null ? null : new PortApiDto(port.Api.User, port.Api.Password, port.Api.Port, port.Api.PortNumber),
            port.Connect.ToString(),
            port.AccPoints.Count == 0 ? port.AvailableCounterCount : port.AccPoints.Count(point => point.Active),
            port.AccPoints.Count == 0 ? port.UnavailableCounterCount : port.AccPoints.Count(point => !point.Active),
            port.AccPoints.Select(point => new EnergyGate.Web.Contracts.Metering.AccPointDto(
                point.Id, point.Name, point.Addr, point.Speed, point.Parity.ToString(), point.Password,
                point.Ktu, point.Kti, point.K_use_db, point.Klf, point.Order, point.Cnst, point.VariantIspoln,
                point.U1, point.K, point.Data.ToString(), point.DevTypeId, point.Auto, point.IsPoll, point.Active,
                point.DeviceDate, point.LogDate, point.Dev_cnst, point.VirtualPortId, point.IsHexPass,
                point.DevTypes is null ? null : new EnergyGate.Web.Contracts.Metering.DevTypeDto(point.DevTypes.Id, point.DevTypes.Name),
                point.Params.Select(parameter => new EnergyGate.Web.Contracts.Metering.ParamDto(parameter.Id, parameter.AccPointId, parameter.tag_id)).ToArray())).ToArray());

    private static async Task<IResult> CheckDatabaseAvailabilityAsync(
        IDbContextFactory<DevicesContext> contextFactory,
        DbConnectionOptions options,
        HttpContext httpContext,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var result = await contextFactory.CheckAvailabilityAsync(
            "Основная БД",
            options.Server ?? string.Empty,
            options.Port,
            cancellationToken,
            loggerFactory.CreateLogger("DatabaseAvailability"));

        var response = new DatabaseAvailabilityResponse(
            result.Name,
            result.Server,
            result.Port,
            result.IsNetworkAvailable,
            result.IsConnectionAvailable,
            result.NetworkStatus.Message,
            result.ConnectionStatus.Message,
            result.CheckedAt);

        if (!result.IsNetworkAvailable || !result.IsConnectionAvailable)
        {
            var message = string.Join("; ", new[]
            {
                result.IsNetworkAvailable ? null : result.NetworkStatus.Message,
                result.IsConnectionAvailable ? null : result.ConnectionStatus.Message
            }.Where(message => !string.IsNullOrWhiteSpace(message)));

            return Results.Json(
                new ApiErrorResponse("database_unavailable", message.Length == 0 ? "База данных недоступна." : message, httpContext.TraceIdentifier),
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        return Results.Ok(response);
    }
}
