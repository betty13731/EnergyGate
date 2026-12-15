using EnergyGate.Common.Options;
using EnergyGate.Common.Enums;
using EnergyGate.Common.Contracts.DevicePolling;
using EnergyGate.Common.Contracts.Http;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Services;
using EnergyGate.Core.BusinessLogic.Extensions;
using EnergyGate.Core.BusinessLogic.Steampower;
using EnergyGate.Core.DataAccess.Context;
using EnergyGate.Core.Domen.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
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
        api.MapGet("/database/availability/all", CheckAllDatabaseAvailabilityAsync);
        api.MapGet("/ports", GetPortsAsync);
        api.MapGet("/ports/{id:int}", GetPortAsync);
        api.MapGet("/ports/availability", GetPortAvailabilityAsync);
        api.MapGet("/ports/{id:int}/counters", GetPortCountersAsync);
        api.MapPut("/ports/{id:int}/coordinates", UpdatePortCoordinatesAsync);
        api.MapGet("/measurements/energy", GetEnergyReadingsAsync);
        api.MapGet("/measurements/power", GetPowerReadingsAsync);
        api.MapGet("/device-polling/configuration", GetPollingConfigurationAsync);
        api.MapGet("/device-polling/last-power-dates", GetLastPowerDatesAsync);
        api.MapPost("/device-polling/batches", SavePollingBatchAsync);
        api.MapPut("/device-polling/point-dates", UpdatePollingPointDatesAsync);
        MapSteampowerReads(api);
        api.MapTreeSchema();
        api.MapPost("/steampower/inputs", SaveSteampowerInputAsync);
        api.MapPost("/steampower/archive/precheck", PrecheckSteampowerPeriodAsync);
        api.MapPut("/steampower/archive/tree", SaveSteampowerArchiveTreeAsync);
        api.MapDelete("/steampower/archive", DeleteSteampowerArchiveAsync);
        api.MapPost("/steampower/cache/clear", ClearSteampowerCacheAsync);
        api.MapPost("/steampower/operations", StartSteampowerOperationAsync);
        api.MapGet("/steampower/operations/{operationId:guid}", GetSteampowerOperationStatusAsync);
        api.MapPost("/steampower/operations/{operationId:guid}/confirmation", ConfirmSteampowerOperationAsync);
        api.MapPost("/steampower/operations/{operationId:guid}/cancel", CancelSteampowerOperationAsync);
        return endpoints;
    }

    private static void MapSteampowerReads(IEndpointRouteBuilder api)
    {
        var reads = api.MapGroup("/steampower").AddEndpointFilter(async (context, next) =>
        {
            var period = context.GetArgument<ReportPeriod>(0);
            if (!IsValidArchivePeriod(period))
                return Results.BadRequest(new ApiErrorResponse("invalid_period",
                    "Укажите дату окончания выбранного периода.", context.HttpContext.TraceIdentifier));
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            return await next(context);
        });

        reads.MapGet("/archive/exists", ([AsParameters] ReportPeriod period, IArchiveDataService archive, CancellationToken ct) =>
            archive.ArchiveExistsAsync(period.Choice, period.Date, ct));

        reads.MapGet("/daily-measurements", ([AsParameters] ReportPeriod period, ISteampowerDailyMeasurementService daily,
            CancellationToken ct, bool forceReload = false) =>
            daily.LoadDailyMeasurementsAsync(period, ct, forceReload));

        reads.MapGet("/archive/audit/points", ([AsParameters] ReportPeriod period, ISteampowerCalculationAuditService audit,
            CancellationToken ct) => audit.AuditArchivePointStateAsync(period, ct));

        reads.MapGet("/archive/audit/calculation", async ([AsParameters] ReportPeriod period, ISteampowerCalculationAuditService audit,
            CancellationToken ct, bool forceReload = false) =>
        {
            var report = await audit.AuditArchiveCalculationAsync(period, ct, forceReload);
            return report with { ReportPath = null };
        });

        reads.MapGet("/workspace", async ([AsParameters] ReportPeriod period, ISteampowerWorkspaceService workspace,
            HttpContext context, CancellationToken ct, bool forceReload = false,
            CalculationStructureChoice structureChoice = CalculationStructureChoice.ArchivedTree) =>
        {
            if (!Enum.IsDefined(structureChoice))
                return Results.BadRequest(new ApiErrorResponse("invalid_structure_choice",
                    "Укажите корректный источник структуры.", context.TraceIdentifier));
            var result = await workspace.LoadWorkspaceDataAsync(period, ct, forceReload, saveNewArchive: false, structureChoice);
            return Results.Ok(new { result.Workspace, result.Templates });
        });
    }

    private static async Task<IResult> PrecheckSteampowerPeriodAsync(
        ReportPeriod period,
        ISteampowerCalculationWorkflowService workflowService,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (period.Date == default || !Enum.IsDefined(period.Choice))
            return Results.BadRequest(new ApiErrorResponse("invalid_period", "Укажите корректный период расчёта.", httpContext.TraceIdentifier));
        return Results.Ok(await workflowService.PrecheckPeriodAsync(period, cancellationToken));
    }

    private static bool IsValidArchivePeriod(ReportPeriod period) =>
        period.Date != default && period.Date.TimeOfDay == TimeSpan.Zero && Enum.IsDefined(period.Choice)
        && !(period.Date.Year == 9999 && period.Date.Month == 12)
        && ReportPeriod.Resolve(period.Date, period.Choice, DateTime.Today) == period;

    private static async Task<IResult> DeleteSteampowerArchiveAsync(
        DateTime date,
        ArchivePeriod choice,
        ISteampowerArchiveSnapshotService service,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var period = new ReportPeriod(date, choice);
        if (!IsValidArchivePeriod(period))
            return Results.BadRequest(new ApiErrorResponse("invalid_steampower_archive",
                "Укажите дату окончания выбранного периода.", httpContext.TraceIdentifier));

        return Results.Ok(await service.DeleteArchiveTreeAsync(period, cancellationToken));
    }

    private static async Task<IResult> SaveSteampowerArchiveTreeAsync(
        DateTime date,
        ArchivePeriod choice,
        MeasurementNodeDto[] nodes,
        ISteampowerArchiveSnapshotService service,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        IResult Invalid(string message) =>
            Results.BadRequest(new ApiErrorResponse("invalid_steampower_archive", message, httpContext.TraceIdentifier));

        var period = new ReportPeriod(date, choice);
        if (!IsValidArchivePeriod(period))
            return Invalid("Укажите дату окончания выбранного периода.");
        if (nodes.Length == 0)
            return Invalid("Нет строк расчёта для сохранения в архив.");

        var levels = new Dictionary<int, int>(nodes.Length);
        foreach (var node in nodes)
        {
            if (node is null || node.Id <= 0 || !levels.TryAdd(node.Id, node.Level))
                return Invalid("Идентификаторы узлов должны быть положительными и уникальными.");
            if (string.IsNullOrWhiteSpace(node.Name) || !Enum.IsDefined(node.Type)
                || !Enum.IsDefined(node.DocId) || !Enum.IsDefined(node.Data))
                return Invalid($"Проверьте название и типы данных узла {node.Id}.");
            if (!HasFiniteArchiveValues(node))
                return Invalid($"Узел {node.Id} содержит некорректное числовое значение.");
        }

        foreach (var node in nodes)
        {
            if (node.ParentId == 0 ? node.Level != 0
                : node.Level <= 0 || !levels.TryGetValue(node.ParentId, out var parentLevel) || parentLevel != node.Level - 1)
                return Invalid($"Проверьте родителя и уровень узла {node.Id}.");
        }

        try
        {
            await service.ReplaceArchiveTreeAsync(nodes, period, cancellationToken);
            return Results.NoContent();
        }
        catch (ArchivePeriodNotFoundException exception)
        {
            return Results.Conflict(new ApiErrorResponse("archive_period_not_found", exception.Message, httpContext.TraceIdentifier));
        }
    }

    private static bool HasFiniteArchiveValues(MeasurementNodeDto node)
    {
        ReadOnlySpan<double?> values = [
            node.Koe, node.Ap, node.ApP, node.ApPPlus, node.ApPMinus, node.BalP, node.Klf,
            node.Ap1, node.Ap2, node.Ap3, node.ApC, node.Cnst, node.Calculated, node.ReportValue,
            node.SppDetailValue, node.SppTotalValue, node.TotalValue, node.Coefficient, node.Accounting
        ];
        foreach (var value in values)
            if (value.HasValue && !double.IsFinite(value.Value)) return false;
        return true;
    }

    private static async Task<IResult> SaveSteampowerInputAsync(
        SteampowerInputRequest input,
        ISteampowerInputService service,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        IResult Invalid(string message) =>
            Results.BadRequest(new ApiErrorResponse("invalid_steampower_input", message, httpContext.TraceIdentifier));

        if (input.Id <= 0)
            return Invalid("Укажите положительный идентификатор точки.");
        if (input.Date == default || input.Date != input.Date.Date || input.Date.Day is not (1 or 11 or 21))
            return Invalid("Укажите начало декады — 1, 11 или 21 число без времени.");
        if (input.Data is not (DataType.Power or DataType.Energy))
            return Invalid("Укажите тип показания Power или Energy.");
        if (input.Value is not double value || !double.IsFinite(value))
            return Invalid("Укажите конечное числовое значение показания.");

        await service.SaveInputAsync(input.Id, input.Date, value, input.Data, cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> ClearSteampowerCacheAsync(
        ISteampowerCalculationWorkflowService workflowService,
        CancellationToken cancellationToken)
    {
        await workflowService.ClearCalculationCacheAsync(cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> StartSteampowerOperationAsync(
        [FromBody] ReportPeriod period,
        [FromQuery] CalculationStructureChoice? structureChoice,
        [FromQuery] bool? replaceArchive,
        ISteampowerCalculationWorkflowService workflowService,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        try
        {
            var operationId = await workflowService.StartOperationAsync(
                period, structureChoice, replaceArchive == true, cancellationToken);
            return Results.Accepted($"/api/steampower/operations/{operationId}", new { operationId });
        }
        catch (ArgumentException exception)
        {
            return Results.BadRequest(new ApiErrorResponse("invalid_calculation_operation", exception.Message, httpContext.TraceIdentifier));
        }
    }

    private static async Task<IResult> GetSteampowerOperationStatusAsync(
        Guid operationId,
        ISteampowerCalculationWorkflowService workflowService,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var status = await workflowService.GetOperationStatusAsync(operationId, cancellationToken);
        return status is null
            ? Results.NotFound(new ApiErrorResponse("calculation_operation_not_found", "Расчётная операция не найдена или её состояние устарело.", httpContext.TraceIdentifier))
            : Results.Ok(status.Audit is null ? status : status with { Audit = status.Audit with { ReportPath = null } });
    }

    private static async Task<IResult> ConfirmSteampowerOperationAsync(
        Guid operationId,
        bool? accepted,
        ISteampowerCalculationWorkflowService workflowService,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!accepted.HasValue)
            return Results.BadRequest(new ApiErrorResponse("invalid_calculation_confirmation", "Укажите accepted=true или accepted=false.", httpContext.TraceIdentifier));
        if (!await workflowService.ConfirmOperationAsync(operationId, accepted.Value, cancellationToken))
            return Results.Conflict(new ApiErrorResponse("calculation_confirmation_not_expected", "Операция сейчас не ожидает подтверждения.", httpContext.TraceIdentifier));
        return Results.Accepted($"/api/steampower/operations/{operationId}");
    }

    private static async Task<IResult> CancelSteampowerOperationAsync(
        Guid operationId,
        ISteampowerCalculationWorkflowService workflowService,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!await workflowService.CancelOperationAsync(operationId, cancellationToken))
            return Results.NotFound(new ApiErrorResponse("calculation_operation_not_found", "Расчётная операция не найдена.", httpContext.TraceIdentifier));
        return Results.Accepted($"/api/steampower/operations/{operationId}");
    }

    private static bool IsDatabaseError(Exception exception) =>
        exception is DbException or RetryLimitExceededException
        || exception.InnerException is not null && IsDatabaseError(exception.InnerException);

    private static async Task<IResult> GetPortsAsync(IVirtualPortService service, CancellationToken cancellationToken) =>
        Results.Ok(await service.GetPortsWithCounterCountsAsync(cancellationToken));

    private static async Task<IResult> GetPortAsync(int id, IVirtualPortService service, HttpContext httpContext, CancellationToken cancellationToken)
    {
        var port = (await service.GetPortsWithCounterCountsAsync(cancellationToken)).FirstOrDefault(item => item.Id == id);
        return port is null
            ? Results.NotFound(new ApiErrorResponse("port_not_found", $"Virtual port {id} was not found.", httpContext.TraceIdentifier))
            : Results.Ok(port);
    }

    private static async Task<IResult> GetPollingConfigurationAsync(IVirtualPortService service, CancellationToken cancellationToken) =>
        Results.Ok(await service.GetAllPorts(cancellationToken) ?? []);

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

    private static async Task<IResult> GetLastPowerDatesAsync(IPointDataService service, CancellationToken cancellationToken)
    {
        var dates = await service.GetLastPowerDates(cancellationToken);
        return Results.Ok(dates.Select(item => new LastPowerDateDto(item.id, item.date)));
    }

    private static async Task<IResult> UpdatePollingPointDatesAsync(
        DevicePollingPointDatesDto[] updates,
        IVirtualPortService service,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (updates.Any(update => update is null || update.AccPointId <= 0))
            return Results.BadRequest(new ApiErrorResponse("invalid_polling_point_dates", "Укажите корректные идентификаторы точек учёта.", httpContext.TraceIdentifier));

        if (updates.Length > 0)
            await service.UpdatePoints(updates.Select(update => new AccPointDto
            {
                Id = update.AccPointId,
                DeviceDate = update.DeviceDate,
                LogDate = update.LogDate
            }), cancellationToken);

        return Results.NoContent();
    }

    private static async Task<IResult> SavePollingBatchAsync(
        HttpRequest request,
        IPointDataService service,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        DevicePollingBatch? batch;
        try
        {
            batch = await request.ReadFromJsonAsync<DevicePollingBatch>(cancellationToken);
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
            return Results.Ok(new DevicePollingBatchAcknowledgement(batch.BatchId, true, commands.Length));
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

    private static IDbCommandContext ToDbCommand(DevicePollingResult result)
    {
        if (result.CommandType is not (DbCommandType.UpdateInstant or DbCommandType.InsertEnergy or DbCommandType.InsertVoltage
            or DbCommandType.InsertError or DbCommandType.InsertPower or DbCommandType.InsertInquiry or DbCommandType.PowerHistorySproc))
            throw new ArgumentOutOfRangeException(nameof(result.CommandType));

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
        return new DbCommandContext(result.CommandType, values);
    }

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

        var response = ToAvailabilityResponse(result);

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

    private static async Task<IResult> CheckAllDatabaseAvailabilityAsync(
        IDbContextFactory<DevicesContext> devicesFactory,
        IDbContextFactory<ArchivesContext> archivesFactory,
        DbConnectionOptions dbOptions,
        ArchiveDbOptions archiveOptions,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger("DatabaseAvailability");
        var primaryTask = devicesFactory.CheckAvailabilityAsync(
            "Основная БД", dbOptions.Server ?? string.Empty, dbOptions.Port, cancellationToken, logger);
        var archiveTask = archivesFactory.CheckAvailabilityAsync(
            "Архивная БД", archiveOptions.Server ?? string.Empty, archiveOptions.Port, cancellationToken, logger);
        var results = await Task.WhenAll(primaryTask, archiveTask);
        return Results.Ok(results.Select(ToAvailabilityResponse).ToArray());
    }

    private static DatabaseAvailabilityResponse ToAvailabilityResponse(DatabaseAvailabilityDto result) => new(
        result.Name,
        result.Server,
        result.Port,
        result.IsNetworkAvailable,
        result.IsConnectionAvailable,
        result.NetworkStatus.Message,
        result.ConnectionStatus.Message,
        result.CheckedAt);
}
