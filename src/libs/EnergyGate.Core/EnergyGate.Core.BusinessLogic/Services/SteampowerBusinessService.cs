using System.Data.Common;
using System.Globalization;
using System.Text;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;
using EnergyGate.Core.DataAccess.Context;
using EnergyGate.Core.DataAccess.Interfaces;
using EnergyGate.Core.Domen.Entities;
using EnergyGate.Common.Enums;
using EnergyGate.Common.Abstractions;
using EnergyGate.Common.Options;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using MeasurementNode = EnergyGate.Core.BusinessLogic.Contracts.MeasurementNodeDto;
using DailyMeasurement = EnergyGate.Core.BusinessLogic.Contracts.DailyMeasurementDto;

namespace EnergyGate.Core.BusinessLogic.Services;

/// <summary>
/// Формирует рабочее пространство из tree_schema или arch_tree_schema,
/// загружает показания и управляет архивными снимками расчёта.
/// </summary>
public class SteampowerBusinessService : ISteampowerBusinessService
{
    private static readonly TimeSpan DailyCacheLifetime = TimeSpan.FromMinutes(1);
    private readonly ISteampowerCalculationCache _calculationCache;
    private readonly IDbContextFactory<ArchivesContext> _archivesFactory;
    private readonly IDbContextFactory<DevicesContext> _devicesFactory;
    private readonly DbConnectionOptions _devicesOptions;
    private readonly ArchiveDbOptions _archivesOptions;
    private readonly IVirtualPortService _virtualPortService;
    private readonly IDbContextFactory<PointDataContext> _pointFactory;
    private readonly IPointDataService _pointDataService;
    public SteampowerBusinessService(
        IDbContextFactory<ArchivesContext> archivesFactory,
        IDbContextFactory<DevicesContext> devicesFactory,
        DbConnectionOptions devicesOptions,
        ArchiveDbOptions archivesOptions,
        IVirtualPortService virtualPortService,
        IDbContextFactory<PointDataContext> pointFactory,
        IPointDataService pointDataService,
        ISteampowerCalculationCache calculationCache)
    {
        _archivesFactory = archivesFactory;
        _devicesFactory = devicesFactory;
        _devicesOptions = devicesOptions;
        _archivesOptions = archivesOptions;
        _virtualPortService = virtualPortService;
        _pointFactory = pointFactory;
        _pointDataService = pointDataService;
        _calculationCache = calculationCache;
    }

    public async Task<IReadOnlyList<DatabaseAvailabilityDto>> CheckDatabaseAvailabilityAsync(CancellationToken cancellationToken = default)
    {
        var checks = new[]
        {
            CheckDatabaseAsync("Основная БД", _devicesOptions.Server ?? string.Empty, _devicesOptions.Port, _devicesFactory, cancellationToken),
            CheckDatabaseAsync("Архивная БД", _archivesOptions.Server ?? string.Empty, _archivesOptions.Port, _archivesFactory, cancellationToken)
        };
        return await Task.WhenAll(checks);
    }

    public async Task<bool> ArchiveExistsAsync(ReportPeriod period, CancellationToken cancellationToken = default)
    {
        await using var archivesContext = await CreateArchivesContextAsync(cancellationToken);
        return await archivesContext.ArchTreeSchema.AsNoTracking()
            .AnyAsync(item => item.Choice == period.Choice && item.Date == period.Date.Date, cancellationToken);
    }

    public async Task<SteampowerPeriodPrecheckResult> PrecheckPeriodAsync(ReportPeriod period, CancellationToken cancellationToken = default)
    {
        var archiveTask = ArchiveExistsAsync(period, cancellationToken);
        var archivedWorkspaceTask = _calculationCache.TryGetPermanentAsync<WorkspaceCacheEntry>(
            GetCacheKey("archived-workspace-v4", period), cancellationToken);
        var calculatedWorkspaceTask = _calculationCache.TryGetPermanentAsync<WorkspaceCacheEntry>(
            GetCacheKey("calculated-workspace-v4", period), cancellationToken);
        var currentWorkspaceTask = _calculationCache.TryGetPermanentAsync<WorkspaceCacheEntry>(
            GetCacheKey("current-tree-workspace-v1", period), cancellationToken);
        var dailyMeasurementsTask = _calculationCache.TryGetAsync<List<DailyMeasurement>>(
            GetCacheKey("daily-v2", period), DailyCacheLifetime, cancellationToken);
        var auditTask = _calculationCache.TryGetPermanentAsync<CalculationAuditReport>(
            GetAuditCacheKey(period), cancellationToken);
        var pointStateTask = _calculationCache.TryGetPermanentAsync<PointStateAuditReport>(
            GetCacheKey("point-state-audit", period), cancellationToken);

        await Task.WhenAll(
            archiveTask,
            archivedWorkspaceTask,
            calculatedWorkspaceTask,
            currentWorkspaceTask,
            dailyMeasurementsTask,
            auditTask,
            pointStateTask);

        var hasArchivedWorkspaceInCache = archivedWorkspaceTask.Result is not null
            || calculatedWorkspaceTask.Result is not null;
        var hasPeriodCache = hasArchivedWorkspaceInCache
            || currentWorkspaceTask.Result is not null
            || dailyMeasurementsTask.Result is not null
            || auditTask.Result is not null
            || pointStateTask.Result is not null;

        return new SteampowerPeriodPrecheckResult(
            archiveTask.Result,
            hasArchivedWorkspaceInCache,
            hasPeriodCache);
    }

    private static async Task<DatabaseAvailabilityDto> CheckDatabaseAsync<TContext>(
        string name,
        string server,
        int port,
        IDbContextFactory<TContext> contextFactory,
        CancellationToken cancellationToken)
        where TContext : DbContext
    {
        var networkTask = CheckNetworkAsync(server, cancellationToken);
        var connection = await CheckDatabaseConnectionAsync(contextFactory, cancellationToken);
        return new DatabaseAvailabilityDto
        {
            Name = name,
            Server = server,
            Port = port,
            NetworkStatus = await networkTask,
            ConnectionStatus = connection,
            CheckedAt = DateTime.Now
        };
    }

    private static async Task<ObjectStatus> CheckDatabaseConnectionAsync<TContext>(
        IDbContextFactory<TContext> contextFactory,
        CancellationToken cancellationToken)
        where TContext : DbContext
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            await using var context = await contextFactory.CreateDbContextAsync(timeout.Token);
            await context.Database.OpenConnectionAsync(timeout.Token);
            await context.Database.CloseConnectionAsync();
            return new ObjectStatus { ObjStatus = Status.Success, Message = "Подключение установлено" };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return new ObjectStatus { ObjStatus = Status.Failed, Message = "Истекло время ожидания подключения (5 секунд)" };
        }
        catch (MySqlException exception)
        {
            return new ObjectStatus { ObjStatus = Status.Failed, Message = $"Не удалось подключиться к MySQL: {exception.Message}" };
        }
        catch (Exception exception)
        {
            return new ObjectStatus { ObjStatus = Status.Failed, Message = exception.Message };
        }
    }

    private static async Task<ObjectStatus> CheckNetworkAsync(string server, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(server))
            return new ObjectStatus { ObjStatus = Status.Failed, Message = "Сервер не задан" };
        try
        {
            return await NetExtensions.GetIPStatus(server).WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            return new ObjectStatus { ObjStatus = Status.Failed, Message = exception.Message };
        }
    }

    private async Task<IArchivesContext> CreateArchivesContextAsync(CancellationToken cancellationToken) =>
        await _archivesFactory.CreateDbContextAsync(cancellationToken);

    private async Task<IPointDataContext> CreatePointContextAsync(CancellationToken cancellationToken) =>
        await _pointFactory.CreateDbContextAsync(cancellationToken);

    private async Task<List<DevicePoint>> LoadDevicePointsAsync(CancellationToken cancellationToken)
    {
        var ports = await _virtualPortService.GetAllPorts(cancellationToken) ?? [];
        return ports
            .SelectMany(port => (port.AccPoints ?? []).Select(point => new DevicePoint(
                point,
                port.Name ?? string.Empty,
                port.Order)))
            .ToList();
    }

    public async Task<(IReadOnlyList<MeasurementNode> Workspace, IReadOnlyList<MeasurementNode> Templates)> LoadWorkspaceDataAsync(
        ReportPeriod period,
        CancellationToken cancellationToken = default,
        bool forceReload = false,
        bool recalculateArchived = true,
        bool saveNewArchive = true,
        CalculationStructureChoice structureChoice = CalculationStructureChoice.ArchivedTree)
    {
        // forceReload запускает новый расчёт, иначе используется сохранённый снимок периода.
        try
        {
            await using var archivesContext = await CreateArchivesContextAsync(cancellationToken);
            var cacheName = structureChoice switch
            {
                CalculationStructureChoice.CurrentTree => "current-tree-workspace-v1",
                CalculationStructureChoice.StoredArchive => "archived-workspace-v4",
                _ => "calculated-workspace-v4"
            };
            var cacheKey = GetCacheKey(cacheName, period);
            if (!forceReload && await _calculationCache.TryGetPermanentAsync<WorkspaceCacheEntry>(cacheKey, cancellationToken) is { } cached)
            {
                CalculationEngine.PopulateSppReportValuesFromStoredValues(cached.Workspace);
                var currentTemplates = await LoadCurrentTreeAsync(archivesContext, cancellationToken, templatesOnly: true);
                return (cached.Workspace, currentTemplates);
            }

            var (archived, workspace) = await LoadWorkspaceTreeAsync(
                archivesContext,
                period,
                cancellationToken,
                forceCurrentTree: structureChoice == CalculationStructureChoice.CurrentTree);
            var points = await LoadDevicePointsAsync(cancellationToken);
            var templates = await LoadCurrentTreeAsync(archivesContext, cancellationToken, templatesOnly: true);
            if (archived)
                ApplyCurrentPointNamesToArchivedTemplates(points, workspace);

            if (archived)
            {
                if (!recalculateArchived)
                {
                    CalculationEngine.PopulateSppReportValuesFromStoredValues(workspace);
                    await _calculationCache.StoreAsync(cacheKey, new WorkspaceCacheEntry(workspace), cancellationToken);
                    return (workspace, templates);
                }

                var archivedValues = workspace.ToDictionary(node => node.Id, CaptureAuditValues);
                var pointStateChanges = CompareArchivedPointState(workspace, points);
                LoadDeviceOrder(points, workspace);
                if (pointStateChanges.Count > 0)
                    ApplyCurrentDeviceMetadataToArchivedNodes(points, workspace);

                await using var pointContext = await CreatePointContextAsync(cancellationToken);
                await LoadCurrentPointDataAsync(pointContext, workspace, period, cancellationToken);
                ResetDerivedValues(workspace);
                CalculationEngine.ApplyDerivedValues(workspace);
                var hasCalculationChanges = HasArchiveCalculationChanges(workspace, archivedValues);
                if (!pointStateChanges.Any(row => row.IsDifference) && !hasCalculationChanges)
                    workspace = await LoadArchivedTreeAsync(archivesContext, period, cancellationToken);

            }
            else
            {
                LoadDeviceMetadata(points, workspace);
                await using var pointContext = await CreatePointContextAsync(cancellationToken);
                await LoadCurrentPointDataAsync(pointContext, workspace, period, cancellationToken);
            }

            if (!archived)
                CalculationEngine.ApplyDerivedValues(workspace);
            else
                CalculationEngine.PopulateSppReportValuesFromStoredValues(workspace);
            if (!archived && saveNewArchive)
            {
                await SaveArchiveAsync(archivesContext, workspace, period, cancellationToken);
                await _calculationCache.StoreAsync(
                    GetAuditCacheKey(period),
                    new CalculationAuditReport(period.Date, period.Choice.ToString(), true, ["Расчёт сформирован и сохранён в архив."], []),
                    cancellationToken);
            }
            await _calculationCache.StoreAsync(cacheKey, new WorkspaceCacheEntry(workspace), cancellationToken);
            return (workspace, templates);
        }
        catch (Exception exception) when (IsDatabaseException(exception))
        {
            return (SampleData(), []);
        }
    }

    public async Task<PointStateAuditReport> AuditArchivePointStateAsync(
        ReportPeriod period,
        CancellationToken cancellationToken = default)
    {
        await using var archivesContext = await CreateArchivesContextAsync(cancellationToken);
        var nodes = await LoadArchivedTreeAsync(archivesContext, period, cancellationToken);
        var points = await LoadDevicePointsAsync(cancellationToken);
        var report = new PointStateAuditReport(
            period.Date,
            period.Choice.ToString(),
            nodes.Count > 0,
            nodes.Count > 0 ? CompareArchivedPointState(nodes, points) : [],
            DateTime.UtcNow);
        await _calculationCache.StoreAsync(GetCacheKey("point-state-audit", period), report, cancellationToken);
        return report;
    }

    private static IReadOnlyList<PointStateAuditRow> CompareArchivedPointState(
        IEnumerable<MeasurementNode> archivedNodes,
        IEnumerable<DevicePoint> currentPoints)
    {
        var currentById = currentPoints.ToDictionary(item => item.Point.Id);
        var rows = new List<PointStateAuditRow>();
        var archivedPoints = archivedNodes.Where(node => node.Type == ObjectType.Point
            && node.DocId is DocumentType.Points or DocumentType.None).ToList();
        var archivedPointIds = archivedPoints.Select(node => node.Id).ToHashSet();
        foreach (var archived in archivedPoints)
        {
            if (!currentById.TryGetValue(archived.Id, out var current))
            {
                rows.Add(new PointStateAuditRow(archived.Id, archived.Name, "Состояние", "есть в архиве", "точка отсутствует"));
                continue;
            }

            AddPointStateDifference(rows, archived, "Название", archived.Name, current.Point.Name ?? string.Empty);
            AddPointStateDifference(rows, archived, "CA", archived.Address, current.Point.Addr.ToString(CultureInfo.InvariantCulture));
            AddPointStateDifference(rows, archived, "Тип данных", archived.Data.ToString(), current.Point.Data.ToString());
            AddPointStateDifference(rows, archived, "Режим", archived.Auto, current.Point.Auto ? "r" : "w");
            AddPointStateDifference(rows, archived, "Порт", archived.ComPort, GetComPort(current));
            AddPointStateDifference(rows, archived, "КП", archived.Klf, current.Point.Klf);
            AddPointStateDifference(rows, archived, "Константа", archived.Cnst, current.Point.Cnst);
            AddPointStateDifference(rows, archived, "Коэффициент", archived.Coefficient, (double?)current.Point.K ?? 0);
        }
        foreach (var current in currentPoints.Where(item => !archivedPointIds.Contains(item.Point.Id)))
            rows.Add(new PointStateAuditRow(current.Point.Id, current.Point.Name ?? string.Empty, "Состояние", "точка отсутствует", "есть сейчас"));
        return rows;
    }

    private static void AddPointStateDifference(
        ICollection<PointStateAuditRow> rows,
        MeasurementNode archived,
        string field,
        string archivedValue,
        string currentValue)
    {
        if (!string.Equals(archivedValue, currentValue, StringComparison.Ordinal))
            rows.Add(new PointStateAuditRow(archived.Id, archived.Name, field, archivedValue, currentValue, IsWarning: true));
    }

    private static void AddPointStateDifference(
        ICollection<PointStateAuditRow> rows,
        MeasurementNode archived,
        string field,
        double? archivedValue,
        double? currentValue)
    {
        if (archivedValue.HasValue == currentValue.HasValue
            && (!archivedValue.HasValue || Math.Abs(archivedValue.Value - currentValue!.Value) <= 0.000001)) return;
        rows.Add(new PointStateAuditRow(
            archived.Id,
            archived.Name,
            field,
            FormatAuditValue(archivedValue),
            FormatAuditValue(currentValue)));
    }

    private static void ApplyCurrentDeviceMetadataToArchivedNodes(
        IEnumerable<DevicePoint> points,
        IEnumerable<MeasurementNode> nodes)
    {
        var devicesById = points.ToDictionary(item => item.Point.Id);
        foreach (var node in nodes.Where(node => node.Type == ObjectType.Point))
        {
            var pointId = node.DocId is DocumentType.BalanceTemplate or DocumentType.SppTemplate
                ? GetArchivePointId(node)
                : node.Id;
            if (devicesById.TryGetValue(pointId, out var device))
                ApplyDeviceMetadata(node, device, includeAccounting: node.DocId is DocumentType.Points or DocumentType.None);
        }
    }

    private static void ApplyCurrentPointNamesToArchivedTemplates(
        IEnumerable<DevicePoint> points,
        IEnumerable<MeasurementNode> nodes)
    {
        var namesById = points.ToDictionary(item => item.Point.Id, item => item.Point.Name ?? string.Empty);
        foreach (var node in nodes.Where(node => node.Type == ObjectType.Point
            && node.DocId is DocumentType.BalanceTemplate or DocumentType.SppTemplate))
        {
            var pointId = GetArchivePointId(node);
            if (namesById.TryGetValue(pointId, out var pointName))
                node.Caption = pointName;
        }
    }

    private static bool HasArchiveCalculationChanges(
        IEnumerable<MeasurementNode> recalculated,
        IReadOnlyDictionary<int, Dictionary<string, double?>> archivedValues)
    {
        foreach (var node in recalculated)
        {
            if (!archivedValues.TryGetValue(node.Id, out var oldValues)) continue;
            var isPoint = node.Type == ObjectType.Point
                && node.DocId is DocumentType.Points or DocumentType.None;
            foreach (var (field, current) in GetAuditValues(node))
            {
                if (isPoint && field != "Accounting" && !CalculationAuditRow.IsPointPeriodMeasurementField(field)) continue;
                if (!oldValues.TryGetValue(field, out var saved)) continue;
                if (saved.HasValue != current.HasValue
                    || saved.HasValue && Math.Abs(saved.Value - current!.Value) > 0.000001)
                    return true;
            }
        }
        return false;
    }

    public async Task<CalculationAuditReport> AuditArchiveCalculationAsync(
        ReportPeriod period,
        CancellationToken cancellationToken = default,
        bool forceReload = false)
    {
        var cacheKey = GetAuditCacheKey(period);
        if (!forceReload && await _calculationCache.TryGetPermanentAsync<CalculationAuditReport>(cacheKey, cancellationToken) is { } cached)
            return cached with { PointStateChanges = null };

        var process = new List<string> { $"Проверка периода {period.Choice} / {period.Date:yyyy-MM-dd}; режим только чтение." };
        await using var archivesContext = await CreateArchivesContextAsync(cancellationToken);
        var archived = await archivesContext.ArchTreeSchema.AsNoTracking()
            .AnyAsync(item => item.Choice == period.Choice && item.Date == period.Date.Date, cancellationToken);
        if (!archived)
        {
            process.Add("Архивный снимок отсутствует; для этой проверки загрузка структуры из tree_schema не заменяет архивный baseline.");
            var missing = new CalculationAuditReport(period.Date, period.Choice.ToString(), false, process, []);
            missing = await WriteAuditReportAsync(missing, cancellationToken);
            await _calculationCache.StoreAsync(cacheKey, missing, cancellationToken);
            return missing;
        }

        var nodes = await LoadArchivedTreeAsync(archivesContext, period, cancellationToken);
        process.Add($"Загружена структура arch_tree_schema: {nodes.Count} строк.");
        var archivedWorkspace = CreateWorkspaceCacheEntry(nodes);
        await _calculationCache.StoreAsync(GetCacheKey("archived-workspace-v4", period), archivedWorkspace, cancellationToken);
        var savedValues = nodes.ToDictionary(node => node.Id, CaptureAuditValues);
        var points = await LoadDevicePointsAsync(cancellationToken);
        var pointStateChanges = CompareArchivedPointState(nodes, points);
        var pointStateReport = new PointStateAuditReport(period.Date, period.Choice.ToString(), true, pointStateChanges, DateTime.UtcNow);
        await _calculationCache.StoreAsync(GetCacheKey("point-state-audit", period), pointStateReport, cancellationToken);
        LoadDeviceOrder(points, nodes);
        var pointStateDifferenceCount = pointStateChanges.Count(row => row.IsDifference);
        if (pointStateChanges.Count > 0)
            ApplyCurrentDeviceMetadataToArchivedNodes(points, nodes);
        await using var pointContext = await CreatePointContextAsync(cancellationToken);
        await LoadCurrentPointDataAsync(pointContext, nodes, period, cancellationToken);
        process.Add("Показания power и граничные energy загружены из источника данных; структура архива не изменялась.");
        var pointMeasurementRows = ComparePointPeriodMeasurements(nodes, savedValues);
        process.Add($"Сначала сверены показания Energy/Power точек: расхождений {pointMeasurementRows.Count(row => row.IsDifference)} из {pointMeasurementRows.Count} полей.");
        ResetDerivedValues(nodes);
        CalculationEngine.ApplyDerivedValues(nodes);
        process.Add("Пересчитаны значения счётчиков, баланса подстанции, SPP и итоговых строк по правилам расчёта.");
        await _calculationCache.StoreAsync(GetCacheKey("calculated-workspace-v4", period), CreateWorkspaceCacheEntry(nodes), cancellationToken);

        var rows = new List<CalculationAuditRow>(pointMeasurementRows);
        foreach (var node in nodes)
        {
            if (!savedValues.TryGetValue(node.Id, out var oldValues)) continue;
            foreach (var (field, newValue) in GetAuditValues(node))
            {
                if (!oldValues.TryGetValue(field, out var saved)) continue;
                var row = new CalculationAuditRow(
                    node.Id,
                    node.Name,
                    node.DocId.ToString(),
                    field,
                    saved,
                    newValue,
                    saved.HasValue && newValue.HasValue ? newValue.Value - saved.Value : null);
                if (!row.IsPointPeriodMeasurement)
                    rows.Add(row);
            }
        }
        process.Add($"Сверено {rows.Count} значений по счётчикам и расчётным строкам; расхождений: {rows.Count(row => row.IsDifference)}, предупреждений: {rows.Count(row => row.IsWarning)}.");
        process.Add($"Состояние точек: расхождений {pointStateDifferenceCount}, предупреждений {pointStateChanges.Count - pointStateDifferenceCount}.");
        var report = new CalculationAuditReport(period.Date, period.Choice.ToString(), true, process, rows, PointStateChanges: pointStateChanges);
        report = await WriteAuditReportAsync(report, cancellationToken);
        await _calculationCache.StoreAsync(cacheKey, report with { PointStateChanges = null }, cancellationToken);
        return report;
    }

    private static async Task<CalculationAuditReport> WriteAuditReportAsync(
        CalculationAuditReport report,
        CancellationToken cancellationToken)
    {
        var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EnergyGate", "Steampower", "audits");
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, $"calculation-{report.PeriodDate:yyyy-MM-dd}-{report.PeriodChoice}-{DateTime.UtcNow:yyyyMMdd-HHmmss}.md");
        var markdown = new StringBuilder();
        markdown.AppendLine($"# Сверка расчёта Steampower за {report.PeriodDate:yyyy-MM}");
        markdown.AppendLine();
        markdown.AppendLine($"- Архив найден: `{report.ArchiveFound}`");
        markdown.AppendLine("- Режим: read-only для MySQL.");
        markdown.AppendLine("- Сравниваются сохранённые в снимке и повторно рассчитанные поля точек учёта, строк баланса, SPP и итогов.");
        markdown.AppendLine("- Разница = пересчитанное значение минус архивное; `∅` обозначает отсутствие значения, а не ноль.");
        markdown.AppendLine();
        markdown.AppendLine("## Этапы");
        foreach (var step in report.Process) markdown.AppendLine($"- {step}");
        markdown.AppendLine();
        markdown.AppendLine("## Поузловая сверка");
        markdown.AppendLine();
        markdown.AppendLine("| ID | Документ | Узел | Поле | Архив | Пересчитано | Разница | Статус |");
        markdown.AppendLine("|---:|---|---|---|---:|---:|---:|---|");
        foreach (var row in report.Rows)
        {
            markdown.AppendLine($"| {row.NodeId} | {row.DocumentType} | {row.NodeName.Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ")} | {row.Field} | {FormatAuditValue(row.ArchivedValue)} | {FormatAuditValue(row.RecalculatedValue)} | {FormatAuditValue(row.Difference)} | {row.Status} |");
        }
        await File.WriteAllTextAsync(path, markdown.ToString(), new UTF8Encoding(false), cancellationToken);
        return report with { ReportPath = path };
    }

    private static string FormatAuditValue(double? value) => value?.ToString("0.########", CultureInfo.InvariantCulture) ?? "∅";

    private static List<CalculationAuditRow> ComparePointPeriodMeasurements(
        IReadOnlyList<MeasurementNode> nodes,
        IReadOnlyDictionary<int, Dictionary<string, double?>> archivedValues)
    {
        var rows = new List<CalculationAuditRow>();
        foreach (var node in nodes.Where(node => node.Type == ObjectType.Point
            && node.DocId is DocumentType.Points or DocumentType.None))
        {
            if (!archivedValues.TryGetValue(node.Id, out var savedValues)) continue;
            foreach (var (field, currentValue) in GetAuditValues(node))
            {
                var row = new CalculationAuditRow(node.Id, node.Name, node.DocId.ToString(), field,
                    null, currentValue, null);
                if (!row.IsPointPeriodMeasurement || !savedValues.TryGetValue(field, out var archivedValue)) continue;
                rows.Add(row with
                {
                    ArchivedValue = archivedValue,
                    Difference = archivedValue.HasValue && currentValue.HasValue
                        ? currentValue.Value - archivedValue.Value
                        : null
                });
            }
        }
        return rows;
    }

    private static WorkspaceCacheEntry CreateWorkspaceCacheEntry(IReadOnlyList<MeasurementNode> workspace)
        => new(workspace);

    private async Task<(bool Archived, List<MeasurementNode> Nodes)> LoadWorkspaceTreeAsync(
        IArchivesContext context,
        ReportPeriod period,
        CancellationToken cancellationToken,
        bool forceCurrentTree = false)
    {
        var archived = !forceCurrentTree && await context.ArchTreeSchema.AsNoTracking()
            .AnyAsync(item => item.Choice == period.Choice && item.Date == period.Date.Date, cancellationToken);
        var nodes = archived
            ? await LoadArchivedTreeAsync(context, period, cancellationToken)
            : await LoadCurrentTreeAsync(context, cancellationToken);
        return (archived, nodes);
    }

    public async Task<IReadOnlyList<DailyMeasurement>> LoadDailyMeasurementsAsync(ReportPeriod period, CancellationToken cancellationToken = default, bool forceReload = false)
    {
        var cacheKey = GetCacheKey("daily-v2", period);
        if (!forceReload && await _calculationCache.TryGetAsync<List<DailyMeasurement>>(cacheKey, DailyCacheLifetime, cancellationToken) is { } cached)
            return cached;

        try
        {
            await using var pointContext = await CreatePointContextAsync(cancellationToken);

            var (monthStart, lastDay, endExclusive) = GetPeriodBounds(period);

            var devices = (await LoadDevicePointsAsync(cancellationToken))
                .Where(device => device.Point.Data == DataType.Power || device.Point.Data == DataType.Energy)
                .Select(device => new MeasurementDevice(
                    device.Point.Id,
                    device.Point.Name ?? string.Empty,
                    device.Point.Addr,
                    device.Point.Data,
                    device.Point.Cnst,
                    device.Point.Klf,
                    device.Point.K,
                    GetComPort(device)))
                .ToList();
            var powerDeviceIds = devices.Where(device => device.Data == DataType.Power)
                .Select(device => device.Id).ToArray();
            var energyDeviceIds = devices
                .Select(device => device.Id).ToArray();
            var powerRows = new List<PowerReading>();
            if (powerDeviceIds.Length > 0)
            {
                powerRows = await pointContext.Powers.AsNoTracking()
                    .Where(item => powerDeviceIds.Contains(item.AccPointId) && item.Date >= monthStart && item.Date < endExclusive)
                    .Select(item => new PowerReading(item.AccPointId, item.Date, item.Ap))
                    .ToListAsync(cancellationToken);
            }
            var energyRows = new List<EnergyReading>();
            if (energyDeviceIds.Length > 0)
            {
                var monthlyEnergyRows = await pointContext.Energies.AsNoTracking()
                    .Where(item => energyDeviceIds.Contains(item.AccPointId) && item.Date >= monthStart && item.Date < endExclusive)
                    .Select(item => new EnergyReading(item.AccPointId, item.Date, item.Ap))
                    .ToListAsync(cancellationToken);
                var previousEnergyRows = await LoadLatestEnergyReadingsAsync(
                    pointContext, energyDeviceIds, monthStart, cancellationToken);
                energyRows.AddRange(previousEnergyRows);
                energyRows.AddRange(monthlyEnergyRows);
            }
            var powerByDevice = powerRows.GroupBy(item => item.AccPointId)
                .ToDictionary(group => group.Key, group => group.GroupBy(item => item.Date.Date)
                    .ToDictionary(day => day.Key, day => day
                        .GroupBy(item => item.Date.Hour)
                        .Sum(hour => hour.Average(item => item.Ap))));
            var energyByDevice = energyRows.GroupBy(item => item.AccPointId)
                .ToDictionary(group => group.Key, group => group.OrderBy(item => item.Date).ToList());
            var result = new List<DailyMeasurement>();

            foreach (var device in devices)
            {
                powerByDevice.TryGetValue(device.Id, out var powerByDay);
                energyByDevice.TryGetValue(device.Id, out var energy);
                powerByDay ??= new Dictionary<DateTime, double>();
                energy ??= [];

                var energyIndex = 0;
                EnergyReading? previous = null;
                while (energyIndex < energy.Count && energy[energyIndex].Date < monthStart)
                    previous = energy[energyIndex++];

                for (var day = monthStart; day <= lastDay; day = day.AddDays(1))
                {
                    var nextDay = day.AddDays(1);
                    var startReading = previous;
                    var endReading = previous;
                    while (energyIndex < energy.Count && energy[energyIndex].Date < nextDay)
                        endReading = energy[energyIndex++];
                    previous = endReading;
                    var hasValue = device.Data == DataType.Power
                        ? powerByDay.ContainsKey(day.Date)
                            || device.Constant != 0
                            || startReading?.Ap is not null && endReading?.Ap is not null
                        : startReading?.Ap is not null && endReading?.Ap is not null;
                    if (!hasValue) continue;

                    result.Add(new DailyMeasurement
                    {
                        DeviceId = device.Id,
                        Address = device.Address.ToString(),
                        Name = device.Name ?? string.Empty,
                        Data = device.Data,
                        Date = day.Date,
                        StartValue = startReading?.Ap,
                        EndValue = endReading?.Ap,
                        PowerValue = device.Data == DataType.Power && powerByDay.TryGetValue(day.Date, out var powerValue) ? powerValue : null,
                        ConstantValue = device.Data == DataType.Power && device.Constant != 0
                            ? device.Constant * 24
                            : null,
                        Coefficient = (double?)device.Coefficient,
                        Klf = (double?)device.Klf,
                        ComPort = device.ComPort
                    });

                }
            }

            var ordered = result.OrderBy(item => item.Date).ThenBy(item => item.DeviceId).ToList();
            ApplyPeriodTotals(ordered);
            await _calculationCache.StoreAsync(cacheKey, ordered, cancellationToken);
            return ordered;
        }
        catch (Exception exception) when (IsDatabaseException(exception))
        {
            return [];
        }
    }

    private async Task<List<MeasurementNode>> LoadCurrentTreeAsync(
        IArchivesContext context,
        CancellationToken cancellationToken,
        bool templatesOnly = false)
    {
        var query = context.TreeSchema.AsNoTracking();
        if (templatesOnly)
            query = query.Where(item => item.DocId == DocumentType.BalanceTemplate || item.DocId == DocumentType.SppTemplate);

        var nodes = await query
            .OrderBy(item => item.Parent).ThenBy(item => item.Id)
            .Select(entity => new MeasurementNode
            {
                Id = entity.Id,
                ParentId = entity.Parent ?? 0,
                DocId = entity.DocId,
                Name = entity.Name,
                Type = entity.Type,
                Sign = ToDisplaySign(entity.Sign),
                TypeId = entity.TypeId ?? 0,
                TypeIdT = entity.TypeIdT ?? 0,
                Code1C = entity.Kod1C ?? string.Empty,
                Tag = entity.Tag ?? string.Empty,
                Koe = entity.Koe,
                Coefficient = 0
            })
            .ToListAsync(cancellationToken);
        AssignLevels(nodes);
        return nodes;
    }

    private async Task<List<MeasurementNode>> LoadArchivedTreeAsync(IArchivesContext context, ReportPeriod period, CancellationToken cancellationToken) 
    {
        try
        {
            var nodes = await context.ArchTreeSchema.AsNoTracking()
                .Where(item => item.Choice == period.Choice && item.Date == period.Date.Date)
                .OrderBy(item => item.Parent).ThenBy(item => item.Id)
                .Select(entity => new MeasurementNode
                {
                    Id = entity.Id,
                    ParentId = entity.Parent ?? 0,
                    DocId = entity.DocId,
                    Name = entity.Name,
                    Type = entity.Type,
                    Sign = ToDisplaySign(entity.Sign),
                    TypeId = entity.TypeId ?? 0,
                    TypeIdT = entity.TypeIdT ?? 0,
                    Code1C = entity.Kod1C ?? string.Empty,
                     Data = ParseDataType(entity.Data),
                    Auto = entity.Auto == true ? "r" : "w",
                    Address = (entity.Addr ?? 0).ToString(),
                    ComPort = entity.ComPort ?? string.Empty,
                    Tag = entity.Tag ?? string.Empty,
                    Koe = entity.Koe,
                    Ap = entity.Ap,
                    ApP = entity.ApP,
                    ApPPlus = entity.ApPPlus,
                    ApPMinus = entity.ApPMinus,
                    BalP = entity.BalP,
                    Coefficient = entity.K,
                    Klf = entity.Klf,
                    Accounting = entity.Ap,
                    TotalValue = entity.DocId == DocumentType.BalanceTotal ? entity.ApP : null,
                    Ap1 = entity.Ap1,
                    Ap2 = entity.Ap2,
                    Ap3 = entity.Ap3,
                    ApC = entity.ApC,
                    Cnst = entity.Cnst
                })
                .ToListAsync(cancellationToken);
            var pointNames = nodes
                .Where(node => node.Type == ObjectType.Point
                    && node.DocId is DocumentType.Points or DocumentType.None)
                .GroupBy(node => node.Id)
                .ToDictionary(
                    group => group.Key,
                    group => (group.FirstOrDefault(node => node.DocId == DocumentType.Points) ?? group.First()).Name);
            foreach (var node in nodes.Where(node => node.Type == ObjectType.Point
                && node.DocId is DocumentType.BalanceTemplate or DocumentType.SppTemplate))
            {
                var pointId = GetArchivePointId(node);
                if (pointId != 0 && pointNames.TryGetValue(pointId, out var pointName))
                    node.ArchivePointName = pointName;
            }
            AssignLevels(nodes);
            return nodes;
        }
        catch (Exception ex) 
        {
            return new List<MeasurementNode>();
        }
    }
    private static void LoadDeviceMetadata(
        IEnumerable<DevicePoint> points,
        List<MeasurementNode> nodes)
    {
        var devicesById = points.ToDictionary(device => device.Point.Id);
        var byId = nodes.ToDictionary(node => node.Id);

        foreach (var device in points)
        {
            var point = device.Point;
            if (!byId.TryGetValue(point.Id, out var node))
            {
                node = new MeasurementNode { Id = point.Id, ParentId = 0, DocId = DocumentType.Points, Type = ObjectType.Point };
                nodes.Add(node);
                byId[point.Id] = node;
            }
            ApplyDeviceMetadata(node, device, includeAccounting: true);
        }

        foreach (var node in nodes.Where(node => node.Type == ObjectType.Point && (node.DocId == DocumentType.BalanceTemplate || node.DocId == DocumentType.SppTemplate) && (node.TypeId != 0 || node.TypeIdT != 0)))
        {
            if (!devicesById.TryGetValue(GetCurrentPointId(node), out var device)) continue;
            ApplyDeviceMetadata(node, device, includeAccounting: false);
        }
    }

    private static string GetCacheKey(string dataType, ReportPeriod period) =>
        $"{dataType}:{period.Choice}:{period.Date:yyyy-MM-dd}";

    private static string GetAuditCacheKey(ReportPeriod period) =>
        GetCacheKey("audit-v2", period);

    private static void ApplyPeriodTotals(IReadOnlyList<DailyMeasurement> rows)
    {
        foreach (var group in rows.GroupBy(row => row.DeviceId))
        {
            var first = group.First();
            double? total;
            if (first.Data == DataType.Power)
            {
                total = group.Where(row => row.AccountingValue.HasValue)
                    .Sum(row => row.AccountingValue.GetValueOrDefault());
            }
            else
            {
                var readings = group.Where(row => row.StartValue.HasValue && row.EndValue.HasValue)
                    .OrderBy(row => row.Date)
                    .ToList();
                total = readings.Count == 0
                    ? null
                    : readings[^1].EndValue - readings[0].StartValue;
            }

            foreach (var row in group) row.PeriodTotal = total;
        }
    }

    private record WorkspaceCacheEntry(IReadOnlyList<MeasurementNode> Workspace);

    private static void ApplyDeviceMetadata(MeasurementNode node, DevicePoint device, bool includeAccounting)
    {
        var point = device.Point;
        node.Caption = point.Name ?? string.Empty;
        node.Address = point.Addr.ToString();
        node.Data = point.Data;
        node.Auto = point.Auto ? "r" : "w";
        node.ComPort = GetComPort(device);
        node.DevOrder = device.PortOrder * 10000;
        node.Klf = point.Klf;
        node.Cnst = point.Cnst;
        if (!includeAccounting) return;

        node.Name = point.Name ?? string.Empty;
        node.ApC = point.Cnst;
        node.Coefficient = (double?)point.K ?? 0;
    }

    private static string GetComPort(DevicePoint device) =>
        string.IsNullOrWhiteSpace(device.PortName)
            ? device.Point.VirtualPortId.ToString()
            : device.PortName;

    private static void LoadDeviceOrder(
        IEnumerable<DevicePoint> points,
        IEnumerable<MeasurementNode> nodes)
    {
        var orders = points.ToDictionary(
            device => device.Point.Id,
            device => device.PortOrder * 10000 + (int)(device.Point.Order ?? 0));

        foreach (var node in nodes.Where(node => node.Type == ObjectType.Point))
        {
            var deviceId = node.DocId is DocumentType.BalanceTemplate or DocumentType.SppTemplate
                ? GetCurrentPointId(node)
                : node.Id;
            if (orders.TryGetValue(deviceId, out var order)) node.DevOrder = order;
        }
    }

    private static async Task LoadCurrentPointDataAsync(
        IPointDataContext pointContext,
        List<MeasurementNode> nodes,
        ReportPeriod period,
        CancellationToken cancellationToken)
    {
        var (monthStart, lastDay, endExclusive) = GetPeriodBounds(period);
        var pointIds = nodes
            .Where(node => node.Type == ObjectType.Point
                && (node.DocId == DocumentType.Points || node.DocId == DocumentType.None)
                && (node.Data == DataType.Power || node.Data == DataType.Energy))
            .Select(node => node.Id)
            .Distinct()
            .ToArray();
        if (pointIds.Length == 0) return;
        var pointIdSet = pointIds.ToHashSet();

        var powerRows = await pointContext.Powers.AsNoTracking()
            .Where(item => pointIds.Contains(item.AccPointId) && item.Date >= monthStart && item.Date < endExclusive)
            .Select(item => new PowerReading(item.AccPointId, item.Date, item.Ap))
            .ToListAsync(cancellationToken);
        var powerPointIds = nodes.Where(node => pointIdSet.Contains(node.Id) && node.Data == DataType.Power)
            .Select(node => node.Id).ToArray();
        var energyPointIds = nodes.Where(node => pointIdSet.Contains(node.Id) && node.Data == DataType.Energy)
            .Select(node => node.Id).ToArray();
        var startRows = await LoadEnergyBoundaryReadingsAsync(pointContext, energyPointIds, monthStart.AddMinutes(-30), monthStart, cancellationToken);
        startRows.AddRange(await LoadEnergyBoundaryReadingsAsync(pointContext, powerPointIds, monthStart.AddMinutes(-45), monthStart, cancellationToken));
        var endRows = await LoadEnergyBoundaryReadingsAsync(pointContext, pointIds, endExclusive.AddMinutes(-30), endExclusive, cancellationToken);
        var starts = startRows.ToDictionary(item => item.AccPointId, item => item.Ap);
        var ends = endRows.ToDictionary(item => item.AccPointId, item => item.Ap);
        var powerByDevice = powerRows.GroupBy(item => item.AccPointId)
            .ToDictionary(group => group.Key, group => group
                .GroupBy(item => item.Date.Date)
                .Sum(day => day.GroupBy(item => item.Date.Hour)
                    .Sum(hour => hour.Average(item => (decimal)item.Ap))));
        var days = (lastDay - monthStart).Days + 1;

        foreach (var node in nodes.Where(node => pointIdSet.Contains(node.Id)))
        {
            if (node.Data == DataType.Power)
            {
                powerByDevice.TryGetValue(node.Id, out var power);
                var hasPower = powerByDevice.ContainsKey(node.Id);
                var klf = node.Klf ?? 1;
                node.Ap1 = hasPower
                    ? (double)Math.Round(power * (decimal)klf, 1, MidpointRounding.AwayFromZero)
                    : null;
                node.Ap2 = starts.TryGetValue(node.Id, out var powerStart)
                    ? Math.Round(powerStart, 1, MidpointRounding.AwayFromZero)
                    : null;
                node.Ap3 = ends.TryGetValue(node.Id, out var powerEnd)
                    ? Math.Round(powerEnd, 1, MidpointRounding.AwayFromZero)
                    : null;
                node.ApC = node.Cnst.GetValueOrDefault() == 0
                    ? null
                    : Math.Round(node.Cnst.Value * 24 * days, 0, MidpointRounding.AwayFromZero);
                node.Accounting = (node.Ap1 ?? 0) + (node.ApC ?? 0);
            }
            else
            {
                node.Ap1 = starts.TryGetValue(node.Id, out var start)
                    ? Math.Round(start, 1, MidpointRounding.AwayFromZero)
                    : null;
                node.Ap2 = ends.TryGetValue(node.Id, out var end)
                    ? Math.Round(end, 1, MidpointRounding.AwayFromZero)
                    : null;
                node.Ap3 = null;
                node.ApC = null;
                node.Cnst = null;
                node.Accounting = node.Ap1.HasValue && node.Ap2.HasValue
                    ? (node.Ap2.Value - node.Ap1.Value) * node.Klf.GetValueOrDefault(1)
                    : 0;
            }
            node.Calculated = node.Accounting.HasValue && node.Coefficient.HasValue
                ? node.Accounting.Value * node.Coefficient.Value
                : null;
        }
    }

    private static void ResetDerivedValues(IEnumerable<MeasurementNode> nodes)
    {
        foreach (var node in nodes)
        {
            if (node.DocId is DocumentType.Points or DocumentType.None && node.Type == ObjectType.Point)
                continue;

            node.Ap = null;
            node.ApP = null;
            node.ApPPlus = null;
            node.ApPMinus = null;
            node.BalP = null;
            node.Calculated = null;
            node.ReportValue = null;
            node.SppDetailValue = null;
            node.SppTotalValue = null;
            node.TotalValue = null;
            node.Accounting = null;
        }
    }

    private static Dictionary<string, double?> CaptureAuditValues(MeasurementNode node) =>
        GetStoredAuditValues(node).ToDictionary(item => item.Field, item => item.Value);

    private static IEnumerable<(string Field, double? Value)> GetStoredAuditValues(MeasurementNode node)
    {
        if (node.Type == ObjectType.Point && node.DocId is DocumentType.Points or DocumentType.None)
        {
            if (node.Data == DataType.Power)
            {
                yield return ("PowerProfile", node.Accounting.HasValue
                    ? node.Accounting.Value - node.ApC.GetValueOrDefault()
                    : null);
                yield return ("PowerStart", node.Ap2);
                yield return ("PowerEnd", node.Ap3);
                yield return ("ApC", node.ApC);
            }
            else
            {
                yield return ("EnergyStart", node.Ap1);
                yield return ("EnergyEnd", node.Ap2);
            }
            yield return ("Accounting", node.Accounting);
        }
        else if (node.DocId == DocumentType.BalanceTemplate)
        {
            if (node.Type == ObjectType.Point) yield return ("Ap", node.Ap);
            yield return ("ApP", node.ApP);
            yield return ("ApPPlus", node.ApPPlus);
            yield return ("ApPMinus", node.ApPMinus);
            yield return ("BalP", node.BalP);
        }
        else if (node.DocId == DocumentType.SppTemplate)
        {
            yield return ("ApP", node.ApP);
        }
        else if (node.DocId == DocumentType.BalanceTotal)
        {
            yield return ("ApP", node.ApP);
        }
    }

    private static IEnumerable<(string Field, double? Value)> GetAuditValues(MeasurementNode node)
    {
        if (node.Type == ObjectType.Point && node.DocId is DocumentType.Points or DocumentType.None)
        {
            if (node.Data == DataType.Power)
            {
                yield return ("PowerProfile", node.Ap1.GetValueOrDefault());
                yield return ("PowerStart", node.Ap2);
                yield return ("PowerEnd", node.Ap3);
                yield return ("ApC", node.ApC ?? 0);
            }
            else
            {
                yield return ("EnergyStart", node.Ap1);
                yield return ("EnergyEnd", node.Ap2);
            }
            yield return ("Accounting", node.Accounting);
        }
        else if (node.DocId == DocumentType.BalanceTemplate)
        {
            if (node.Type == ObjectType.Point) yield return ("Ap", node.Ap);
            yield return ("ApP", node.ApP);
            yield return ("ApPPlus", node.ApPPlus);
            yield return ("ApPMinus", node.ApPMinus);
            yield return ("BalP", node.BalP);
        }
        else if (node.DocId == DocumentType.SppTemplate)
        {
            if (node.Type == ObjectType.Point) yield return ("Ap", node.Ap);
            yield return ("ApP", node.ApP);
        }
        else if (node.DocId == DocumentType.BalanceTotal)
        {
            yield return ("ApP", node.TotalValue);
        }
    }


    public async Task SaveArchiveTreeAsync(
        IReadOnlyList<MeasurementNode> nodes,
        ReportPeriod period,
        CancellationToken cancellationToken = default)
    {
        if (nodes.Count == 0)
            throw new InvalidOperationException("Нет строк расчёта для сохранения в архив.");

        await ExecuteArchiveTransactionAsync(async context =>
        {
            var archiveExists = await context.Archs.AsNoTracking().AnyAsync(
                item => item.Choice == period.Choice && item.Date == period.Date.Date,
                cancellationToken);
            if (!archiveExists)
                throw new InvalidOperationException("Для периода нет записи в archs. Сначала сформируйте расчёт через кнопку проверки архива.");

            await DeleteArchiveTreeRowsAsync(context, period, cancellationToken);
            foreach (var level in nodes.OrderBy(node => node.Level).GroupBy(node => node.Level))
            {
                context.ArchTreeSchema.AddRange(level.Select(node => CreateArchiveTreeSchemaRow(node, period)));
                await context.SaveChangesAsync(cancellationToken);
            }
        }, cancellationToken);
        await InvalidatePeriodCacheAsync(period, cancellationToken);
        var entry = new WorkspaceCacheEntry(nodes);
        await _calculationCache.StoreAsync(GetCacheKey("archived-workspace-v4", period), entry, cancellationToken);
        await _calculationCache.StoreAsync(GetCacheKey("calculated-workspace-v4", period), entry, cancellationToken);
    }

    public async Task<int> DeleteArchiveTreeAsync(ReportPeriod period, CancellationToken cancellationToken = default)
    {
        var deleted = await DeleteArchiveTreeDataAsync(period, cancellationToken);
        await ClearPeriodCalculationCacheAsync(period, cancellationToken);
        return deleted;
    }

    public async Task<int> DeleteArchiveTreeDataAsync(ReportPeriod period, CancellationToken cancellationToken = default)
    {
        var deleted = 0;
        await ExecuteArchiveTransactionAsync(async context =>
        {
            deleted = await DeleteArchiveTreeRowsAsync(context, period, cancellationToken);
            await context.Archs
                .Where(item => item.Choice == period.Choice && item.Date == period.Date.Date)
                .ExecuteDeleteAsync(cancellationToken);
        }, cancellationToken);
        return deleted;
    }

    public Task ClearPeriodCalculationCacheAsync(ReportPeriod period, CancellationToken cancellationToken = default) =>
        InvalidatePeriodCacheAsync(period, cancellationToken);

    private async Task ExecuteArchiveTransactionAsync(
        Func<ArchivesContext, Task> operation,
        CancellationToken cancellationToken)
    {
        await using var strategyContext = await _archivesFactory.CreateDbContextAsync(cancellationToken);
        var strategy = strategyContext.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var context = await _archivesFactory.CreateDbContextAsync(cancellationToken);
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            await operation(context);
            await transaction.CommitAsync(cancellationToken);
        });
    }

    private static async Task<int> DeleteArchiveTreeRowsAsync(
        ArchivesContext context,
        ReportPeriod period,
        CancellationToken cancellationToken)
    {
        var remaining = await context.ArchTreeSchema
            .Where(item => item.Choice == period.Choice && item.Date == period.Date.Date)
            .Select(item => new { item.Id, item.Parent })
            .ToListAsync(cancellationToken);
        var count = remaining.Count;

        while (remaining.Count > 0)
        {
            var parentIds = remaining.Where(item => item.Parent.HasValue)
                .Select(item => item.Parent!.Value)
                .ToHashSet();
            var leaves = remaining.Where(item => !parentIds.Contains(item.Id))
                .Select(item => item.Id)
                .ToArray();
            if (leaves.Length == 0)
                throw new InvalidOperationException("В arch_tree_schema обнаружен цикл parent. Архив не удалён.");

            foreach (var batch in leaves.Chunk(500))
                await context.ArchTreeSchema
                    .Where(item => item.Choice == period.Choice && item.Date == period.Date.Date && batch.Contains(item.Id))
                    .ExecuteDeleteAsync(cancellationToken);
            var deletedIds = leaves.ToHashSet();
            remaining.RemoveAll(item => deletedIds.Contains(item.Id));
        }
        return count;
    }

    private async Task InvalidatePeriodCacheAsync(ReportPeriod period, CancellationToken cancellationToken)
    {
        await _calculationCache.RemoveAsync(
        [
            GetCacheKey("current-tree-workspace-v1", period),
            GetCacheKey("archived-workspace-v4", period),
            GetCacheKey("calculated-workspace-v4", period),
            GetCacheKey("daily-v2", period),
            GetAuditCacheKey(period),
            GetCacheKey("point-state-audit", period)
        ], cancellationToken);
    }

    private record DevicePoint(AccPointDto Point, string PortName, int PortOrder);
    private record MeasurementDevice(int Id, string Name, int Address, DataType Data, float Constant, float Klf, float? Coefficient, string ComPort);
    private record PowerReading(int AccPointId, DateTime Date, double Ap);
    private record EnergyReading(int AccPointId, DateTime Date, double Ap);

    private static int GetCurrentPointId(MeasurementNode node) => node.TypeId != 0 ? node.TypeId : node.TypeIdT;
    private static int GetArchivePointId(MeasurementNode node) => node.TypeIdT != 0 ? node.TypeIdT : node.TypeId;

    private static (DateTime MonthStart, DateTime LastDay, DateTime EndExclusive) GetPeriodBounds(ReportPeriod period)
    {
        var monthStart = new DateTime(period.Date.Year, period.Date.Month, 1);
        var lastDay = period.Date.Date < monthStart.AddMonths(1).AddDays(-1)
            ? period.Date.Date
            : monthStart.AddMonths(1).AddDays(-1);
        return (monthStart, lastDay, lastDay.AddDays(1));
    }

    private static async Task<List<EnergyReading>> LoadLatestEnergyReadingsAsync(
        IPointDataContext pointContext,
        IReadOnlyCollection<int> pointIds,
        DateTime before,
        CancellationToken cancellationToken)
    {
        var latestDates = pointContext.Energies.AsNoTracking()
            .Where(item => pointIds.Contains(item.AccPointId) && item.Date < before)
            .GroupBy(item => item.AccPointId)
            .Select(group => new { AccPointId = group.Key, Date = group.Max(item => item.Date) });
        return await (
            from energy in pointContext.Energies.AsNoTracking()
            join latest in latestDates
                on new { energy.AccPointId, energy.Date } equals new { latest.AccPointId, latest.Date }
            select new EnergyReading(energy.AccPointId, energy.Date, energy.Ap))
            .ToListAsync(cancellationToken);
    }

    private static async Task<List<EnergyReading>> LoadEnergyBoundaryReadingsAsync(
        IPointDataContext pointContext,
        IReadOnlyCollection<int> pointIds,
        DateTime fromInclusive,
        DateTime toInclusive,
        CancellationToken cancellationToken)
    {
        var latestDates = pointContext.Energies.AsNoTracking()
            .Where(item => pointIds.Contains(item.AccPointId) && item.Date >= fromInclusive && item.Date <= toInclusive)
            .GroupBy(item => item.AccPointId)
            .Select(group => new { AccPointId = group.Key, Date = group.Max(item => item.Date) });
        return await (
            from energy in pointContext.Energies.AsNoTracking()
            join latest in latestDates
                on new { energy.AccPointId, energy.Date } equals new { latest.AccPointId, latest.Date }
            select new EnergyReading(energy.AccPointId, energy.Date, energy.Ap))
            .ToListAsync(cancellationToken);
    }

    private static async Task SaveArchiveAsync(
        IArchivesContext context,
        IReadOnlyList<MeasurementNode> nodes,
        ReportPeriod period,
        CancellationToken cancellationToken)
    {
        var archiveExists = await context.Archs.AnyAsync(
            item => item.Choice == period.Choice && item.Date == period.Date.Date,
            cancellationToken);
        if (!archiveExists)
            context.Archs.Add(new Arch
            {
                Choice = period.Choice,
                Date = period.Date.Date,
                DateF = DateTime.Now
            });
        foreach (var level in nodes.OrderBy(item => item.Level).GroupBy(item => item.Level))
        {
            context.ArchTreeSchema.AddRange(level.Select(node => CreateArchiveTreeSchemaRow(node, period)));
            await context.SaveChangesAsync(cancellationToken);
        }
    }

    private static ArchTreeSchema CreateArchiveTreeSchemaRow(MeasurementNode node, ReportPeriod period) => new()
    {
        Id = node.Id,
        Name = node.Name,
        Type = node.Type,
        Parent = node.ParentId == 0 ? null : node.ParentId,
        Sign = ToDatabaseSign(node.Sign),
        TypeId = node.TypeId == 0 ? null : node.TypeId,
        TypeIdT = node.TypeIdT == 0 ? null : node.TypeIdT,
        DocId = node.DocId,
        Koe = node.Koe,
        Tag = string.IsNullOrEmpty(node.Tag) ? null : node.Tag,
        Choice = period.Choice,
        Date = period.Date.Date,
        ApC = node.Type == ObjectType.Point ? node.ApC ?? 0 : node.ApC,
        Fl = null,
        K = node.Coefficient,
        Addr = int.TryParse(node.Address, out var address) ? address : null,
        Ap = node.DocId is DocumentType.Points or DocumentType.None ? node.Accounting : node.Ap,
        Cnst = node.Cnst,
        Klf = node.Klf,
        Auto = node.Auto switch { "r" => true, "w" => false, _ => null },
        Data = node.Data switch { DataType.Power => "power", DataType.Energy => "energy", _ => null },
        Ap1 = node.Data == DataType.Power ? null : node.Ap1,
        Ap2 = node.Ap2,
        Ap3 = node.Ap3,
        ApPlus = node.ApPPlus,
        ApMinus = node.ApPMinus,
        Bal = node.BalP,
        ApP = node.DocId == DocumentType.BalanceTotal ? node.TotalValue : node.ApP,
        ApPPlus = node.ApPPlus,
        ApPMinus = node.ApPMinus,
        BalP = node.BalP,
        ComPort = string.IsNullOrEmpty(node.ComPort) ? null : node.ComPort,
        Kod1C = string.IsNullOrEmpty(node.Code1C) ? null : node.Code1C
    };


    private static void AssignLevels(IReadOnlyList<MeasurementNode> nodes)
    {
        var byId = nodes.ToDictionary(item => item.Id);
        var children = nodes.GroupBy(item => item.ParentId)
            .ToDictionary(group => group.Key, group => group.ToList());
        var levels = new Dictionary<int, int>(nodes.Count);
        var pending = new Stack<MeasurementNode>(nodes.Where(item => item.ParentId == 0));

        while (pending.TryPop(out var node))
        {
            if (levels.ContainsKey(node.Id)) continue;
            var level = node.ParentId == 0 || !levels.TryGetValue(node.ParentId, out var parentLevel)
                ? 0
                : parentLevel + 1;
            levels[node.Id] = node.Level = level;
            if (children.TryGetValue(node.Id, out var descendants))
                foreach (var child in descendants) pending.Push(child);
        }

        foreach (var node in nodes)
        {
            if (levels.ContainsKey(node.Id)) continue;

            var path = new List<MeasurementNode>();
            var visited = new HashSet<int>();
            var current = node;
            while (!levels.ContainsKey(current.Id) && visited.Add(current.Id) && byId.TryGetValue(current.ParentId, out var parent))
            {
                path.Add(current);
                current = parent;
            }

            var level = levels.GetValueOrDefault(current.Id);
            for (var index = path.Count - 1; index >= 0; index--)
                levels[path[index].Id] = ++level;
            foreach (var item in path) item.Level = levels[item.Id];
        }
    }

    public async Task SaveInputAsync(int id, DateTime date, double value, DataType data, CancellationToken cancellationToken = default)
    {
        var commandType = data switch
        {
            DataType.Power => DbCommandType.UpdatePower,
            DataType.Energy => DbCommandType.UpdateEnergy,
            _ => throw new ArgumentException($"Unsupported input type: {data}", nameof(data))
        };

        await _pointDataService.ExecuteBatchCommand(
            [new DbCommandContext(commandType, new Dictionary<string, object>
            {
                ["@id"] = id,
                ["@date"] = date,
                ["@data0"] = value
            })], cancellationToken);
    }

    private static bool IsDatabaseException(Exception exception) => exception is DbException || exception.InnerException is DbException;
    private static string? ToDatabaseSign(string? sign) => sign switch { "+" => "in", "-" => "out", "__" => "spr", "" => null, _ => sign };
    private static string ToDisplaySign(string? sign) => sign switch { "in" => "+", "out" => "-", "spr" => "__", _ => sign ?? string.Empty };

    private static DataType ParseDataType(string? value) => value?.ToLowerInvariant() switch
    {
        "power" => DataType.Power,
        "energy" => DataType.Energy,
        _ => DataType.None
    };

    private static IReadOnlyList<MeasurementNode> SampleData() =>
    [
        new() { Id = 1, ParentId = 0, Name = "Пигментный завод", Type = ObjectType.Group },
        new() { Id = 2, ParentId = 1, Name = "Производственный корпус", Type = ObjectType.Group },
        new() { Id = 3, ParentId = 2, Name = "Основной счетчик", Type = ObjectType.Point, Address = "A-01", TypeId = 0, Sign = "+", Coefficient = 1, Accounting = 12450 },
        new() { Id = 4, ParentId = 2, Name = "Вспомогательный счетчик", Type = ObjectType.Point, Address = "A-02", TypeId = 0, Sign = "-", Coefficient = 1, Accounting = 3200 }
    ];
}
