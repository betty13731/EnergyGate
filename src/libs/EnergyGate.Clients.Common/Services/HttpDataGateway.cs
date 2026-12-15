using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Common.Abstractions;
using EnergyGate.Common.Contracts.DevicePolling;
using EnergyGate.Common.Contracts.Http;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Services;
using EnergyGate.Core.BusinessLogic.Steampower;
using EnergyGate.Core.Domen.Contracts;
using EnergyGate.DeviceFactory.Abstractions;
using System.Net;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace EnergyGate.Clients.Common.Services;

/// <summary>Предоставляет операции Metering через HTTP.</summary>
public class HttpDataGateway(HttpClient client) : IDataGateway, IDeviceDataGateway, IVirtualPortService, ISteampowerCalculationWorkflowService, ITreeSchemaCrudService
{
    public IDeviceDataGateway DeviceData => this;
    public IVirtualPortService VirtualPorts => this;
    public ISteampowerBusinessService Steampower => throw new NotSupportedException("Операции расчёта Steampower через WebApi ещё не поддерживаются.");
    public ITreeSchemaCrudService TreeSchema => this;
    public IReadOnlyList<string> Stages => SteampowerCalculationWorkflowService.StageNames;

    public Task<SteampowerPeriodPrecheckResult> PrecheckPeriodAsync(ReportPeriod period, CancellationToken cancellationToken = default) =>
        PostJsonAsync<SteampowerPeriodPrecheckResult>("api/steampower/archive/precheck", period, cancellationToken);

    public async Task ClearCalculationCacheAsync(CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(HttpMethod.Post, "api/steampower/cache/clear", cancellationToken);
    }

    public async Task<Guid> StartOperationAsync(
        ReportPeriod period,
        CalculationStructureChoice? structureChoice,
        bool replaceArchive,
        CancellationToken cancellationToken = default)
    {
        var query = $"?replaceArchive={replaceArchive.ToString().ToLowerInvariant()}";
        if (structureChoice.HasValue) query += $"&structureChoice={Uri.EscapeDataString(structureChoice.Value.ToString())}";
        using var response = await SendAsync(HttpMethod.Post, $"api/steampower/operations{query}", cancellationToken, JsonContent.Create(period));
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        return json.RootElement.GetProperty("operationId").GetGuid();
    }

    public async Task<SteampowerCalculationWorkflowResult?> GetOperationStatusAsync(Guid operationId, CancellationToken cancellationToken = default) =>
        await GetJsonAsync<SteampowerCalculationWorkflowResult>($"api/steampower/operations/{operationId}", cancellationToken);

    public async Task<bool> ArchiveExistsAsync(ReportPeriod period, CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(HttpMethod.Get, $"api/steampower/archive/exists?{ArchivePeriodQuery(period)}", cancellationToken);
        return await response.Content.ReadFromJsonAsync<bool>(cancellationToken: cancellationToken);
    }

    public async Task<IReadOnlyList<DailyMeasurementDto>> LoadDailyMeasurementsAsync(
        ReportPeriod period, CancellationToken cancellationToken = default, bool forceReload = false) =>
        await GetJsonAsync<DailyMeasurementDto[]>($"api/steampower/daily-measurements?{ArchivePeriodQuery(period)}&forceReload={forceReload}", cancellationToken);

    public Task<CalculationAuditReport> AuditArchiveCalculationAsync(
        ReportPeriod period, CancellationToken cancellationToken = default, bool forceReload = false) =>
        GetJsonAsync<CalculationAuditReport>($"api/steampower/archive/audit/calculation?{ArchivePeriodQuery(period)}&forceReload={forceReload}", cancellationToken);

    public Task<PointStateAuditReport> AuditArchivePointStateAsync(ReportPeriod period, CancellationToken cancellationToken = default) =>
        GetJsonAsync<PointStateAuditReport>($"api/steampower/archive/audit/points?{ArchivePeriodQuery(period)}", cancellationToken);

    public async Task<(IReadOnlyList<MeasurementNodeDto> Workspace, IReadOnlyList<MeasurementNodeDto> Templates)> LoadWorkspaceDataAsync(
        ReportPeriod period, CancellationToken cancellationToken = default, bool forceReload = false,
        bool saveNewArchive = false, CalculationStructureChoice structureChoice = CalculationStructureChoice.ArchivedTree)
    {
        if (saveNewArchive)
            throw new InvalidOperationException("Для создания архива запустите расчёт с подтверждением сохранения.");
        var result = await GetJsonAsync<WorkspaceResponse>(
            $"api/steampower/workspace?{ArchivePeriodQuery(period)}&forceReload={forceReload}&structureChoice={structureChoice}", cancellationToken);
        return (result.Workspace, result.Templates);
    }

    private record WorkspaceResponse(IReadOnlyList<MeasurementNodeDto> Workspace, IReadOnlyList<MeasurementNodeDto> Templates);

    private const string TreePath = "api/steampower/tree-schema";

    public async Task<IReadOnlyList<TreeSchemaDto>> GetAllAsync(DocumentType? documentType = null, CancellationToken cancellationToken = default) =>
        await GetJsonAsync<TreeSchemaDto[]>(documentType is null ? TreePath : $"{TreePath}?documentType={documentType}", cancellationToken);

    public async Task<IReadOnlyList<TreeSchemaDto>> GetChildrenAsync(DocumentType documentType, int parentId, CancellationToken cancellationToken = default) =>
        await GetJsonAsync<TreeSchemaDto[]>($"{TreePath}?documentType={documentType}&parentId={parentId}", cancellationToken);

    public Task<TreeSchemaDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
        SendTreeNodeAsync(HttpMethod.Get, $"{TreePath}/{id}", cancellationToken);

    public Task<TreeSchemaDto?> GetByDocumentAndIdAsync(DocumentType documentType, int id, CancellationToken cancellationToken = default) =>
        SendTreeNodeAsync(HttpMethod.Get, $"{TreePath}/{id}?documentType={documentType}", cancellationToken);

    public async Task<TreeSchemaDto> CreateAsync(CreateTreeSchemaDto request, CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(HttpMethod.Post, TreePath, cancellationToken, JsonContent.Create(request));
        if (response.StatusCode != HttpStatusCode.Created)
            throw new HttpRequestException("Сервер не подтвердил создание узла.", null, response.StatusCode);
        return await ReadJsonAsync<TreeSchemaDto>(response, cancellationToken);
    }

    public Task<TreeSchemaDto?> UpdateAsync(UpdateTreeSchemaDto request, CancellationToken cancellationToken = default) =>
        SendTreeNodeAsync(HttpMethod.Put, $"{TreePath}/{request.Id}", cancellationToken, JsonContent.Create(request));

    private async Task<TreeSchemaDto?> SendTreeNodeAsync(HttpMethod method, string path, CancellationToken cancellationToken, HttpContent? content = null)
    {
        try
        {
            using var response = await SendAsync(method, path, cancellationToken, content);
            if (response.StatusCode != HttpStatusCode.OK)
                throw new HttpRequestException("Сервер не вернул узел структуры.", null, response.StatusCode);
            return await ReadJsonAsync<TreeSchemaDto>(response, cancellationToken);
        }
        catch (HttpRequestException exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<bool> DeleteAsync(DocumentType documentType, int id, CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await SendAsync(HttpMethod.Delete, $"{TreePath}/{id}?documentType={documentType}", cancellationToken);
            if (response.StatusCode != HttpStatusCode.NoContent)
                throw new HttpRequestException("Сервер не подтвердил удаление узла.", null, response.StatusCode);
            return true;
        }
        catch (HttpRequestException exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }
    }

    public async Task SaveArchiveTreeAsync(IReadOnlyList<MeasurementNodeDto> nodes, ReportPeriod period, CancellationToken cancellationToken = default)
    {
        var path = $"api/steampower/archive/tree?{ArchivePeriodQuery(period)}";
        using var response = await SendAsync(HttpMethod.Put, path, cancellationToken, JsonContent.Create(nodes));
        if (response.StatusCode != System.Net.HttpStatusCode.NoContent)
            throw new HttpRequestException("Сервер не подтвердил сохранение архива.", null, response.StatusCode);
    }

    public async Task<int> DeleteArchiveTreeAsync(ReportPeriod period, CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(HttpMethod.Delete, $"api/steampower/archive?{ArchivePeriodQuery(period)}", cancellationToken);
        if (response.StatusCode != HttpStatusCode.OK)
            throw new HttpRequestException("Сервер не подтвердил удаление архива.", null, response.StatusCode);
        var deleted = await response.Content.ReadFromJsonAsync<int?>(cancellationToken: cancellationToken);
        return deleted is >= 0 ? deleted.Value : throw new HttpRequestException("Сервер не вернул число удалённых строк архива.");
    }

    private static string ArchivePeriodQuery(ReportPeriod period) =>
        FormattableString.Invariant($"date={period.Date:yyyy-MM-ddTHH:mm:ss.fffffff}&choice={period.Choice}");

    public async Task SaveInputAsync(int id, DateTime date, double value, DataType data, CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(HttpMethod.Post, "api/steampower/inputs", cancellationToken,
            JsonContent.Create(new SteampowerInputRequest(id, date, value, data)));
        if (response.StatusCode != System.Net.HttpStatusCode.NoContent)
            throw new HttpRequestException("Сервер не подтвердил сохранение показания.", null, response.StatusCode);
    }

    public async Task<bool> ConfirmOperationAsync(Guid operationId, bool accepted, CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(
            HttpMethod.Post,
            $"api/steampower/operations/{operationId}/confirmation?accepted={accepted.ToString().ToLowerInvariant()}",
            cancellationToken);
        return true;
    }

    public async Task<bool> CancelOperationAsync(Guid operationId, CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(HttpMethod.Post, $"api/steampower/operations/{operationId}/cancel", cancellationToken);
        return true;
    }

    public Task<SteampowerCalculationWorkflowResult?> RunAsync(
        ReportPeriod period,
        bool replaceArchive,
        CalculationStructureChoice structureChoice,
        Func<string, string, Task<bool>> confirmAsync,
        Action<SteampowerCalculationProgress> reportProgress,
        CancellationToken cancellationToken = default) =>
        SteampowerCalculationWorkflowService.MonitorAsync(
            this, period, replaceArchive, structureChoice, confirmAsync, reportProgress, cancellationToken);

    public async Task<IReadOnlyList<DatabaseAvailabilityDto>> CheckDatabaseAvailabilityAsync(
        DatabaseAvailabilityScope scope, CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(scope))
            throw new ArgumentOutOfRangeException(nameof(scope));
        var databases = scope == DatabaseAvailabilityScope.All
            ? await GetJsonAsync<DatabaseAvailabilityResponse[]>("api/database/availability/all", cancellationToken)
            : [await GetJsonAsync<DatabaseAvailabilityResponse>("api/database/availability", cancellationToken)];
        return databases.Select(database => new DatabaseAvailabilityDto
        {
            Name = database.Name,
            Server = database.Server,
            Port = database.Port,
            NetworkStatus = new ObjectStatus
            {
                ObjStatus = database.NetworkAvailable ? Status.Success : Status.Failed,
                Message = database.NetworkMessage
            },
            ConnectionStatus = new ObjectStatus
            {
                ObjStatus = database.ConnectionAvailable ? Status.Success : Status.Failed,
                Message = database.ConnectionMessage
            },
            CheckedAt = database.CheckedAt
        }).ToArray();
    }

    public async Task<IEnumerable<VirtualPortDto>?> GetPortsAsync(CancellationToken cancellationToken = default) =>
        await GetJsonAsync<VirtualPortDto[]>("api/device-polling/configuration", cancellationToken);

    public Task<IEnumerable<VirtualPortDto>?> GetAllPorts(CancellationToken cancellationToken = default) =>
        GetPortsAsync(cancellationToken);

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

    public Task ApplyPortCoordinatesAsync(
        int portId,
        PortCoordinatesAction action,
        SchematicPortCoordinates? coordinates,
        CancellationToken cancellationToken = default) =>
        SendPortCoordinatesCommandAsync(portId, action, coordinates, cancellationToken);

    private async Task SendPortCoordinatesCommandAsync(
        int portId,
        PortCoordinatesAction action,
        SchematicPortCoordinates? coordinates,
        CancellationToken cancellationToken)
    {
        var command = new { action = action.ToString(), coordinates };
        using var response = await SendAsync(
            HttpMethod.Put,
            $"api/ports/{portId}/coordinates",
            cancellationToken,
            JsonContent.Create(command));
    }

    public async Task<IEnumerable<(int Id, DateTime Date)>> GetLastPowerDatesAsync(CancellationToken cancellationToken = default) =>
        (await GetJsonAsync<LastPowerDateDto[]>("api/device-polling/last-power-dates", cancellationToken))
        .Select(date => (date.AccPointId, date.Date)).ToArray();

    public async Task UpdatePointsAsync(IEnumerable<AccPointDto>? points, CancellationToken cancellationToken = default)
    {
        var updates = points?.Select(point => new DevicePollingPointDatesDto(point.Id, point.DeviceDate, point.LogDate)).ToArray();
        if (updates is not { Length: > 0 })
            return;

        using var response = await SendAsync(HttpMethod.Put, "api/device-polling/point-dates", cancellationToken, JsonContent.Create(updates));
    }

    public Task UpdatePoints(IEnumerable<AccPointDto>? points, CancellationToken cancellationToken = default) =>
        UpdatePointsAsync(points, cancellationToken);

    public async Task<DevicePollingBatchAcknowledgement> SavePollingBatchAsync(DevicePollingBatch batch, CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(HttpMethod.Post, "api/device-polling/batches", cancellationToken, JsonContent.Create(batch));
        return await ReadJsonAsync<DevicePollingBatchAcknowledgement>(response, cancellationToken);
    }

    private async Task<T> GetJsonAsync<T>(string path, CancellationToken cancellationToken) where T : class
    {
        using var response = await SendAsync(HttpMethod.Get, path, cancellationToken);
        return await ReadJsonAsync<T>(response, cancellationToken);
    }

    private async Task<T> PostJsonAsync<T>(string path, object value, CancellationToken cancellationToken) where T : class
    {
        using var response = await SendAsync(HttpMethod.Post, path, cancellationToken, JsonContent.Create(value));
        return await ReadJsonAsync<T>(response, cancellationToken);
    }

    private static async Task<T> ReadJsonAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken) where T : class =>
        await response.Content.ReadFromJsonAsync<T>(cancellationToken: cancellationToken)
        ?? throw new HttpRequestException("WebApi вернул пустой JSON-ответ.");

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method, string path, CancellationToken cancellationToken, HttpContent? content = null)
    {
        using var request = new HttpRequestMessage(method, path) { Content = content };
        HttpResponseMessage response;
        try
        {
            response = await client.SendAsync(request, cancellationToken);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested && exception.InnerException is TimeoutException)
        {
            throw new TimeoutException($"Истекло время ожидания WebApi для {method} {path}.", exception);
        }

        if (response.IsSuccessStatusCode)
            return response;

        using (response)
        {
            ApiErrorResponse? error = null;
            try
            {
                if (response.Content.Headers.ContentType?.MediaType == "application/json")
                    error = await response.Content.ReadFromJsonAsync<ApiErrorResponse>(cancellationToken: cancellationToken);
            }
            catch (JsonException)
            {
                // Некоторые ошибки прокси и хоста не содержат ApiErrorResponse.
            }

            var message = error is { Message.Length: > 0 }
                ? $"{error.Message} ({error.Code}, traceId: {error.TraceId})"
                : $"WebApi вернул HTTP {(int)response.StatusCode} для {method} {path}.";
            throw new HttpRequestException(message, null, response.StatusCode);
        }
    }
}
