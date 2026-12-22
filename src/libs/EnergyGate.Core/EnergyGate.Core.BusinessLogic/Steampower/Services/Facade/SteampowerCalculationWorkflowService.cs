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
        bool replaceArchive,
        CancellationToken cancellationToken = default)
    {
        ValidatePeriod(period);
        if (structureChoice.HasValue && !Enum.IsDefined(structureChoice.Value))
            throw new ArgumentException("Укажите корректный источник структуры расчёта.", nameof(structureChoice));

        RemoveExpiredOperations();
        var operation = new SteampowerCalculationOperation(
            Guid.NewGuid(), period, structureChoice, replaceArchive, StageNames);
        _operations[operation.Id] = operation;
        _ = Task.Run(() => ExecuteAsync(operation));
        return Task.FromResult(operation.Id);
    }

    public Task<SteampowerCalculationWorkflowResult?> GetOperationStatusAsync(
        Guid operationId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(_operations.TryGetValue(operationId, out var operation) ? operation.CreateStatus() : null);

    public Task<bool> ConfirmOperationAsync(Guid operationId, bool accepted, CancellationToken cancellationToken = default) =>
        Task.FromResult(_operations.TryGetValue(operationId, out var operation) && operation.Confirm(accepted));

    public Task<bool> CancelOperationAsync(Guid operationId, CancellationToken cancellationToken = default) =>
        Task.FromResult(_operations.TryGetValue(operationId, out var operation) && operation.Cancel());

    public Task<SteampowerCalculationWorkflowResult?> RunAsync(
        ReportPeriod period,
        bool replaceArchive,
        CalculationStructureChoice structureChoice,
        Func<string, string, Task<bool>> confirmAsync,
        Action<SteampowerCalculationProgress> reportProgress,
        CancellationToken cancellationToken = default) =>
        MonitorAsync(this, period, replaceArchive, structureChoice, confirmAsync, reportProgress, cancellationToken);

    public static async Task<SteampowerCalculationWorkflowResult?> MonitorAsync(
        ISteampowerCalculationWorkflowService operationService,
        ReportPeriod period,
        bool replaceArchive,
        CalculationStructureChoice structureChoice,
        Func<string, string, Task<bool>> confirmAsync,
        Action<SteampowerCalculationProgress> reportProgress,
        CancellationToken cancellationToken = default)
    {
        var operationId = await operationService.StartOperationAsync(
            period, structureChoice, replaceArchive, cancellationToken);
        var reportedProgress = 0;

        try
        {
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var status = await operationService.GetOperationStatusAsync(operationId, cancellationToken)
                    ?? throw new InvalidOperationException($"Операция расчёта {operationId} не найдена.");

                while (reportedProgress < status.Progress.Count)
                    reportProgress(status.Progress[reportedProgress++]);

                if (status.OperationState == "AwaitingConfirmation")
                {
                    var accepted = await confirmAsync(
                        status.ConfirmationTitle ?? "Сохранение нового архива",
                        status.ConfirmationMessage ?? "Сохранить расчёт в архив?");
                    if (!await operationService.ConfirmOperationAsync(operationId, accepted, cancellationToken))
                        throw new InvalidOperationException("Операция больше не ожидает подтверждения.");
                    continue;
                }

                if (status.OperationState == "Succeeded") return status;
                if (status.OperationState is "Failed" or "Cancelled")
                {
                    var failed = status.OperationState == "Failed";
                    var stage = status.Progress.LastOrDefault()?.StageIndex ?? 0;
                    reportProgress(new SteampowerCalculationProgress(
                        StageNames[stage], stage, StageNames.Count,
                        failed ? status.ErrorMessage ?? "Ошибка расчёта." : "Расчёт остановлен.",
                        failed ? SteampowerCalculationProgressKind.StageFailed : SteampowerCalculationProgressKind.Stopped));
                    return null;
                }

                await Task.Delay(PollInterval, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await operationService.CancelOperationAsync(operationId, CancellationToken.None);
            throw;
        }
    }

    private async Task ExecuteAsync(SteampowerCalculationOperation operation)
    {
        try
        {
            var result = await ExecuteCalculationAsync(operation);
            if (result is null)
            {
                operation.SetState("Cancelled");
                return;
            }
            operation.SetResult(result);
            operation.SetState("Succeeded");
        }
        catch (OperationCanceledException) when (operation.CancellationToken.IsCancellationRequested)
        {
            operation.SetState("Cancelled");
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Steampower calculation operation {OperationId} failed.", operation.Id);
            operation.Fail(exception.Message);
        }
    }

    private async Task<SteampowerCalculationWorkflowResult?> ExecuteCalculationAsync(SteampowerCalculationOperation operation)
    {
        var period = operation.Period;
        var cancellationToken = operation.CancellationToken;
        var structureChoice = operation.StructureChoice ?? CalculationStructureChoice.CurrentTree;
        operation.Report(SteampowerCalculationProgressKind.StageStarted, "Загрузка снимка и сверка с архивом.", 0);
        var snapshot = await businessService.CreateCalculationRunSnapshotAsync(period, structureChoice, cancellationToken);
        if (structureChoice == CalculationStructureChoice.StoredArchive && !snapshot.ArchiveFound)
            throw new ArchivePeriodNotFoundException();
        if (!snapshot.ArchiveFound && structureChoice != CalculationStructureChoice.CurrentTree)
        {
            structureChoice = CalculationStructureChoice.CurrentTree;
            snapshot = await businessService.CreateCalculationRunSnapshotAsync(period, structureChoice, cancellationToken);
        }

        var audit = await businessService.AuditArchiveCalculationFromSnapshotAsync(snapshot, cancellationToken);
        if (audit.ArchiveFound && audit.PointStateChanges is null)
        {
            var pointAudit = await businessService.AuditArchivePointStateAsync(period, cancellationToken);
            audit = audit with { PointStateChanges = pointAudit.Rows };
        }
        if (audit.ArchiveFound)
            audit = audit with { TemplateChanges = ArchiveComparisonService.CompareTemplates(snapshot.ArchivedWorkspace, snapshot.Templates) };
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
        var workspaceTask = businessService.LoadWorkspaceDataFromSnapshotAsync(snapshot, saveNewArchive: false, cancellationToken);
        var dailyTask = businessService.LoadDailyMeasurementsFromSnapshotAsync(snapshot, cancellationToken);
        await Task.WhenAll(workspaceTask, dailyTask);
        var (workspace, templates) = await workspaceTask;
        var daily = await dailyTask;
        operation.Report(SteampowerCalculationProgressKind.StageCompleted,
            $"Получено узлов: {workspace.Count}; дневных измерений: {daily.Count}.", 2);

        var saved = false;
        string? saveError = null;
        operation.Report(SteampowerCalculationProgressKind.StageStarted, "Проверка перед сохранением архива.", 3);
        if (!snapshot.ArchiveFound || operation.ReplaceArchive && structureChoice == CalculationStructureChoice.CurrentTree)
        {
            var title = snapshot.ArchiveFound ? "Заменить архив?" : "Сохранить новый архив?";
            var message = snapshot.ArchiveFound
                ? $"Заменить строки архива за {period.Date:dd.MM.yyyy} результатом расчёта по текущей структуре?"
                : $"Сохранить расчёт за {period.Date:dd.MM.yyyy} в архив?";
            var warning = SteampowerReadingsCompleteness.GetWarning(snapshot);
            if (warning is not null)
            {
                warnings++;
                operation.Report(SteampowerCalculationProgressKind.Message, warning, 3);
                message = warning + Environment.NewLine + message;
            }
            operation.WaitForConfirmation(title, message);
            if (await operation.AwaitConfirmationAsync())
            {
                try
                {
                    if (workspace.Count == 0)
                        throw new InvalidOperationException("Нет строк расчёта для сохранения.");
                    if (snapshot.ArchiveFound)
                        await archiveService.ReplaceArchiveTreeAsync(workspace, period, cancellationToken);
                    else
                        await archiveService.SaveArchiveSnapshotAsync(workspace, period, cancellationToken);
                    saved = true;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Не удалось подтвердить сохранение архива за {Date}.", period.Date);
                    saveError = "Расчёт готов. Сохранение не подтверждено. Проверьте архив перед повторной записью.";
                }
            }
        }
        operation.Report(SteampowerCalculationProgressKind.StageCompleted,
            saveError ?? (saved ? "Расчёт сохранён." : "Архив не изменён."), 3);

        return new SteampowerCalculationWorkflowResult(
            workspace, templates, daily, structureChoice, saved, snapshot.ArchiveFound || saved,
            differences, pointChanges, warnings, DeletedArchiveRows: null, PeriodCacheCleared: false)
        {
            Audit = audit,
            ErrorMessage = saveError
        };
    }

    private void RemoveExpiredOperations()
    {
        var cutoff = DateTimeOffset.UtcNow - OperationLifetime;
        foreach (var (id, operation) in _operations)
            if (operation.IsExpired(cutoff)) _operations.TryRemove(id, out _);
    }
}
