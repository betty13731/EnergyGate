using System.Collections.Concurrent;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;
using Microsoft.Extensions.Logging;

namespace EnergyGate.Core.BusinessLogic.Services;

/// <summary>Выполняет расчёт Steampower и хранит состояние его длительной операции.</summary>
public class SteampowerCalculationWorkflowService(
    ISteampowerBusinessService businessService,
    IArchiveSnapshotService archiveService,
    ILogger<SteampowerCalculationWorkflowService> logger) : ISteampowerCalculationWorkflowService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan OperationLifetime = TimeSpan.FromHours(2);
    public static IReadOnlyList<string> StageNames { get; } =
    [
        "Проверка архива и текущего расчёта",
        "Загрузка показаний",
        "Расчёт и дневная расшифровка",
        "Сохранение архива"
    ];

    private readonly ConcurrentDictionary<Guid, SteampowerCalculationOperation> _operations = new();
    public IReadOnlyList<string> Stages => StageNames;

    public Task<SteampowerPeriodPrecheckResult> PrecheckPeriodAsync(
        ReportPeriod period,
        CancellationToken cancellationToken = default)
    {
        ValidatePeriod(period);
        return businessService.PrecheckPeriodAsync(period, cancellationToken);
    }

    public Task SetArchiveFrozenAsync(ReportPeriod period, bool frozen, CancellationToken cancellationToken)
    {
        ValidatePeriod(period);
        return archiveService.SetArchiveFrozenAsync(period, frozen, cancellationToken);
    }

    private static void ValidatePeriod(ReportPeriod period)
    {
        if (!period.IsCompleted(DateTime.Today))
            throw new ArgumentException("Укажите дату окончания завершённого расчётного периода.", nameof(period));
    }


    public Task<Guid> StartOperationAsync(
        ReportPeriod period,
        CalculationStructureChoice? structureChoice,
        bool publish,
        CancellationToken cancellationToken = default,
        bool unifiedCalculation = false)
    {
        ValidatePeriod(period);
        if (structureChoice.HasValue && !Enum.IsDefined(structureChoice.Value))
            throw new ArgumentException("Укажите корректный источник структуры расчёта.", nameof(structureChoice));

        if (publish && structureChoice is not (CalculationStructureChoice.CurrentTree or CalculationStructureChoice.ArchivedTree))
            throw new ArgumentException("Укажите текущую или архивную структуру для сохранения.", nameof(structureChoice));

        cancellationToken.ThrowIfCancellationRequested();
        RemoveExpiredOperations();
        var operation = new SteampowerCalculationOperation(
            Guid.NewGuid(), period, structureChoice, publish, unifiedCalculation, StageNames);
        _operations[operation.Id] = operation;
        _ = Task.Run(() => ExecuteAsync(operation));
        return Task.FromResult(operation.Id);
    }

    public Task<SteampowerCalculationWorkflowResult?> GetOperationStatusAsync(
        Guid operationId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(_operations.TryGetValue(operationId, out var operation) ? operation.CreateStatus() : null);

    public Task<bool> CancelOperationAsync(Guid operationId, CancellationToken cancellationToken = default) =>
        Task.FromResult(_operations.TryGetValue(operationId, out var operation) && operation.Cancel());

    public Task<SteampowerCalculationWorkflowResult?> RunAsync(
        ReportPeriod period,
        bool publish,
        CalculationStructureChoice structureChoice,
        Action<SteampowerCalculationProgress> reportProgress,
        CancellationToken cancellationToken = default,
        bool unifiedCalculation = false) =>
        MonitorAsync(this, period, publish, structureChoice, reportProgress, cancellationToken, unifiedCalculation);

    public static async Task<SteampowerCalculationWorkflowResult?> MonitorAsync(
        ISteampowerCalculationWorkflowService operationService,
        ReportPeriod period,
        bool publish,
        CalculationStructureChoice structureChoice,
        Action<SteampowerCalculationProgress> reportProgress,
        CancellationToken cancellationToken = default,
        bool unifiedCalculation = false)
    {
        Guid? operationId = null;
        try
        {
            operationId = await operationService.StartOperationAsync(
                period, structureChoice, publish, cancellationToken, unifiedCalculation);
            var reportedProgress = 0;
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var status = await operationService.GetOperationStatusAsync(operationId.Value, cancellationToken)
                    ?? throw new InvalidOperationException($"Операция расчёта {operationId} не найдена.");

                while (reportedProgress < status.Progress.Count)
                    reportProgress(status.Progress[reportedProgress++]);

                if (status.OperationState == "Succeeded")
                {
                    if (publish && !status.SaveNewArchive)
                        throw new InvalidOperationException("Отказ — сервер не подтвердил сохранение. Проверьте архив.");
                    return status;
                }
                if (status.OperationState is "Failed" or "Cancelled")
                {
                    var failed = status.OperationState == "Failed";
                    var stage = status.Progress.LastOrDefault()?.StageIndex ?? 0;
                    reportProgress(new SteampowerCalculationProgress(
                        StageNames[stage], stage, StageNames.Count,
                        failed ? status.ErrorMessage ?? "Ошибка расчёта." : "Расчёт остановлен.",
                        failed ? SteampowerCalculationProgressKind.StageFailed : SteampowerCalculationProgressKind.Stopped));
                    return failed && status.Workspace.Count > 0 ? status : null;
                }

                if (status.OperationState != "Running")
                    throw new InvalidOperationException("Сервер не поддерживает выбранный сценарий расчёта.");

                await Task.Delay(PollInterval, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            if (operationId.HasValue)
                await operationService.CancelOperationAsync(operationId.Value, CancellationToken.None);
            throw;
        }
        catch (Exception ex) when (publish && ex is HttpRequestException or TimeoutException or IOException
            or System.Text.Json.JsonException or OperationCanceledException)
        {
            throw new InvalidOperationException("Отказ — сохранение не подтверждено. Проверьте архив", ex);
        }
    }

    private async Task ExecuteAsync(SteampowerCalculationOperation operation)
    {
        try
        {
            operation.SetResult(await ExecuteCalculationAsync(operation));
        }
        catch (OperationCanceledException) when (operation.CancellationToken.IsCancellationRequested)
        {
            operation.SetState("Cancelled");
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Steampower calculation operation {OperationId} failed.", operation.Id);
            operation.Fail(operation.Publish ? $"Отказ — {exception.Message}" : exception.Message);
        }
    }

    private async Task<SteampowerCalculationWorkflowResult> ExecuteCalculationAsync(SteampowerCalculationOperation operation)
    {
        var period = operation.Period;
        var cancellationToken = operation.CancellationToken;
        var structureChoice = operation.StructureChoice ?? CalculationStructureChoice.CurrentTree;
        operation.Report(SteampowerCalculationProgressKind.StageStarted, "Загрузка снимка и сверка с архивом.", 0);
        var snapshot = await businessService.CreateCalculationRunSnapshotAsync(period, structureChoice, cancellationToken);
        if (!snapshot.ArchiveFound && structureChoice != CalculationStructureChoice.CurrentTree)
            throw new InvalidOperationException("Архива нет. Расчёт по архивной структуре недоступен.");

        snapshot.UnifiedCalculation = operation.UnifiedCalculation;
        var audit = await businessService.AuditArchiveCalculationFromSnapshotAsync(snapshot, cancellationToken);
        if (audit.ArchiveFound)
            audit = audit with { TemplateChanges = ArchiveComparisonService.CompareTemplates(snapshot.ArchivedWorkspace, snapshot.Templates, operation.UnifiedCalculation) };
        operation.SetAudit(audit);

        var stateRows = (audit.PointStateChanges ?? []).Concat(audit.TemplateChanges);
        var pointChanges = audit.Rows.Count(row => row.IsDifference && row.IsPointAccounting);
        var differences = audit.Rows.Count(row => row.IsDifference) + stateRows.Count(row => row.IsDifference);
        var warnings = audit.Rows.Count(row => row.IsWarning) + stateRows.Count(row => row.IsWarning);
        operation.Report(SteampowerCalculationProgressKind.StageCompleted,
            audit.ArchiveFound
                ? $"Архив найден; расхождений: {differences}, предупреждений: {warnings}."
                : "Архив не найден; будет использована текущая структура tree_schema.", 0);

        operation.Report(SteampowerCalculationProgressKind.StageStarted, "Загрузка показаний расчётного запуска.", 1);
        await businessService.LoadCurrentCalculationRunDataAsync(snapshot, cancellationToken);
        operation.Report(SteampowerCalculationProgressKind.StageCompleted, "Показания загружены; расчёт использует снимок запуска.", 1);

        operation.Report(SteampowerCalculationProgressKind.StageStarted, "Расчёт и дневная расшифровка.", 2);
        var workspaceTask = businessService.LoadWorkspaceDataFromSnapshotAsync(
            snapshot, cancellationToken, applyConventionalCalculation: !operation.UnifiedCalculation);
        var dailyTask = businessService.LoadDailyMeasurementsFromSnapshotAsync(snapshot, cancellationToken);
        await Task.WhenAll(workspaceTask, dailyTask);
        var (workspace, templates) = await workspaceTask;
        var daily = await dailyTask;
        IReadOnlyList<MeasurementNodeDto> unifiedWorkspace = operation.UnifiedCalculation
            ? UnifiedCalculationEngine.Calculate(UnifiedCalculationWorkspace.FromUnifiedTree(workspace))
            : [];
        operation.Report(SteampowerCalculationProgressKind.StageCompleted,
            $"Получено узлов: {workspace.Count}; дневных измерений: {daily.Count}.", 2);

        var saved = false;
        var dateF = snapshot.DateF;
        var frozen = snapshot.IsFrozen;
        string? saveError = null;
        cancellationToken.ThrowIfCancellationRequested();
        if (operation.Publish)
        {
            operation.Report(SteampowerCalculationProgressKind.StageStarted, "Сохранение расчёта.", 3);
            if (workspace.Count == 0)
                throw new InvalidOperationException("Нет строк расчёта для сохранения.");
            if (operation.UnifiedCalculation && unifiedWorkspace.Count == 0)
                throw new InvalidOperationException("Единый расчёт не сформирован: в структуре отсутствует корень «Дебаланс».");

            try
            {
                var archiveRows = operation.UnifiedCalculation
                    ? unifiedWorkspace.Concat(workspace.Where(IsPointSource)).ToArray()
                    : workspace;
                dateF = await archiveService.SaveArchiveSnapshotAsync(archiveRows, period, cancellationToken);
                saved = true;
            }
            catch (ArchiveFrozenException ex)
            {
                frozen = true;
                saveError = $"Отказ — {ex.Message}";
            }
            catch (ArchiveSaveNotConfirmedException)
            {
                saveError = "Отказ — сохранение не подтверждено. Проверьте архив";
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Ошибка записи архива за {Date}.", period.Date);
                saveError = "Отказ — ошибка записи архива в базу данных.";
            }

            if (saved)
                operation.Report(SteampowerCalculationProgressKind.StageCompleted, "Расчёт сохранён.", 3);
        }

        return new SteampowerCalculationWorkflowResult(
            workspace, templates, daily, structureChoice, saved, snapshot.ArchiveFound || saved || frozen,
            differences, pointChanges, warnings, DeletedArchiveRows: null, PeriodCacheCleared: false)
        {
            Audit = audit,
            IsFrozen = frozen,
            DateF = dateF,
            ErrorMessage = saveError,
            UnifiedWorkspace = unifiedWorkspace
        };
    }

    private static bool IsPointSource(MeasurementNodeDto node) =>
        node.Type == ObjectType.Point && node.DocId is DocumentType.Points or DocumentType.None;

    private void RemoveExpiredOperations()
    {
        var cutoff = DateTimeOffset.UtcNow - OperationLifetime;
        foreach (var (id, operation) in _operations)
            if (operation.IsExpired(cutoff)) _operations.TryRemove(id, out _);
    }
}
