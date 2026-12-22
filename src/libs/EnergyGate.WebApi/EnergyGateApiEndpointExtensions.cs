using EnergyGate.Common.Options;
using EnergyGate.Common.Enums;
using EnergyGate.Common.Contracts.DevicePolling;
using EnergyGate.Common.Contracts.Http;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Services;
using EnergyGate.Core.BusinessLogic.Extensions;
using EnergyGate.Core.BusinessLogic.Steampower;
using EnergyGate.WebApi.Steampower;
using EnergyGate.WebApi.Meters;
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
        api.MapPost("/steampower/input/workspace", async ([FromBody] ReportPeriod period,
            ISteampowerBusinessService service, HttpContext context, CancellationToken ct) =>
        {
            if (!IsValidArchivePeriod(period))
                return InvalidArchivePeriod(context);
            return Results.Ok(await service.LoadInputWorkspaceAsync(period, ct));
        });
        api.MapSteampowerPorts();
        api.MapMeasurements();
        api.MapGet("/device-polling/configuration", GetPollingConfigurationAsync);
        api.MapGet("/device-polling/last-power-dates", GetLastPowerDatesAsync);
        api.MapPost("/device-polling/batches", SavePollingBatchAsync).Accepts<DevicePollingBatch>("application/json");
        api.MapPut("/device-polling/point-dates", UpdatePollingPointDatesAsync);
        api.MapTreeSchema();
        api.MapPost("/steampower/archive/precheck", PrecheckSteampowerPeriodAsync);
        api.MapPut("/steampower/archive/frozen", async ([AsParameters] ReportPeriod period, bool frozen,
            ISteampowerCalculationWorkflowService workflow, HttpContext context, CancellationToken ct) =>
        {
            if (!IsValidArchivePeriod(period) || !period.IsCompleted(DateTime.Today)) return InvalidArchivePeriod(context);
            try
            {
                await workflow.SetArchiveFrozenAsync(period, frozen, ct);
                return Results.NoContent();
            }
            catch (ArchivePeriodNotFoundException ex)
            {
                return Results.Conflict(new ApiErrorResponse("archive_period_not_found", ex.Message, context.TraceIdentifier));
            }
        });
        api.MapPost("/steampower/operations", StartSteampowerOperationAsync);
        api.MapGet("/steampower/operations/{operationId:guid}", GetSteampowerOperationStatusAsync);
        api.MapPost("/steampower/operations/{operationId:guid}/confirmation", ConfirmSteampowerOperationAsync);
        api.MapPost("/steampower/operations/{operationId:guid}/cancel", CancelSteampowerOperationAsync);
        return endpoints;
    }

    private static async Task<IResult> PrecheckSteampowerPeriodAsync(
        ReportPeriod period,
        ISteampowerCalculationWorkflowService workflowService,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        try
        {
            return Results.Ok(await workflowService.PrecheckPeriodAsync(period, cancellationToken));
        }
        catch (ArgumentException exception) when (exception.ParamName == nameof(period))
        {
            return Results.BadRequest(new ApiErrorResponse("invalid_period", exception.Message, httpContext.TraceIdentifier));
        }
    }

    private static bool IsValidArchivePeriod(ReportPeriod period) =>
        period.Date != default && period.Date.TimeOfDay == TimeSpan.Zero && Enum.IsDefined(period.Choice)
        && !(period.Date.Year == 9999 && period.Date.Month == 12)
        && ReportPeriod.Resolve(period.Date, period.Choice, DateTime.Today) == period;

    private static IResult InvalidArchivePeriod(HttpContext context) =>
        Results.BadRequest(new ApiErrorResponse("invalid_steampower_archive",
            "Укажите дату окончания выбранного периода.", context.TraceIdentifier));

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


    private static async Task<IResult> GetPollingConfigurationAsync(IVirtualPortService service, CancellationToken cancellationToken) =>
        Results.Ok(await service.GetAllPorts(cancellationToken) ?? []);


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
            commands = PollingBatchCommands.Create(batch);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or KeyNotFoundException or FormatException)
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
            loggerFactory.CreateLogger("DatabaseAvailability"), options.Database);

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
            "Основная БД", dbOptions.Server ?? string.Empty, dbOptions.Port, cancellationToken, logger, dbOptions.Database);
        var archiveTask = archivesFactory.CheckAvailabilityAsync(
            "Архивная БД", archiveOptions.Server ?? string.Empty, archiveOptions.Port, cancellationToken, logger, archiveOptions.Database);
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
        result.CheckedAt) { DatabaseName = result.DatabaseName };
}
