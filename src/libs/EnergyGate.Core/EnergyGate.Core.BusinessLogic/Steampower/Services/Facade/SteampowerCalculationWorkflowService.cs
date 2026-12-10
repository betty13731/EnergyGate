using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Services;

/// <summary>Выполняет сценарий расчёта периода и сообщает о ходе его этапов.</summary>
public class SteampowerCalculationWorkflowService : ISteampowerCalculationWorkflowService
{
    public IReadOnlyList<string> Stages { get; } =
    [
        "Определение периода отчёта",
        "Удаление архива из базы (по выбору)",
        "Очистка кеша выбранного периода (по выбору)",
        "Проверка архива и текущего расчёта",
        "Подтверждение действий по результатам сверки",
        "Загрузка рабочего пространства и дневных данных",
        "Формирование представлений и шаблонов",
        "Завершение расчёта"
    ];

    public async Task<SteampowerCalculationWorkflowResult?> RunAsync(
        ISteampowerBusinessService businessService,
        ReportPeriod period,
        bool forceReload,
        bool deleteArchiveAndCache,
        CalculationStructureChoice structureChoice,
        Func<string, string, Task<bool>> confirmAsync,
        Action<SteampowerCalculationProgress> reportProgress,
        CancellationToken cancellationToken = default)
    {
        int? deletedArchiveRows = null;
        var periodCacheCleared = false;
        var hasArchive = false;
        var currentStageIndex = 0;

        void Report(SteampowerCalculationProgressKind kind, string details, string? stage = null)
        {
            var stageName = stage ?? (currentStageIndex < Stages.Count ? Stages[currentStageIndex] : string.Empty);
            reportProgress(new SteampowerCalculationProgress(stageName, currentStageIndex, Stages.Count, details, kind));
        }

        void StartStage(int index)
        {
            currentStageIndex = index;
            Report(SteampowerCalculationProgressKind.StageStarted, Stages[index], Stages[index]);
        }

        void CompleteStage(string details) => Report(SteampowerCalculationProgressKind.StageCompleted, details);

        void AddMessage(string message) => Report(SteampowerCalculationProgressKind.Message, message);

        void Stop(string message) => Report(SteampowerCalculationProgressKind.Stopped, message);

        try
        {
            StartStage(0);
            AddMessage($"Выбран период: {period.Label} {period.Date:yyyy-MM-dd}.");
            CompleteStage($"Выбран период: {period.Label} {period.Date:yyyy-MM-dd}.");

            StartStage(1);
            if (deleteArchiveAndCache)
            {
                if (!await confirmAsync(
                        "Удаление архива и кеша",
                        $"Удалить строки arch_tree_schema, запись периода из archs и локальный кеш за {period.Label} {period.Date:yyyy-MM-dd}?"))
                {
                    Stop("Формирование отменено: удаление архива не подтверждено.");
                    return null;
                }

                deletedArchiveRows = await businessService.DeleteArchiveTreeDataAsync(period, cancellationToken);
                AddMessage($"Удалено строк архива: {deletedArchiveRows}; запись периода из archs удалена.");
                CompleteStage($"Удалено строк архива: {deletedArchiveRows}; запись периода из archs удалена.");
            }
            else
            {
                CompleteStage("Удаление архива из базы не выбрано.");
            }

            StartStage(2);
            if (deleteArchiveAndCache)
            {
                await businessService.ClearPeriodCalculationCacheAsync(period, cancellationToken);
                periodCacheCleared = true;
                AddMessage("Кеш расчёта, сверки и дневных данных выбранного периода очищен.");
                CompleteStage("Кеш расчёта, сверки и дневных данных выбранного периода очищен.");
            }
            else
            {
                CompleteStage("Очистка кеша не выбрана.");
            }

            StartStage(3);
            AddMessage("Проверка архива и предварительного расчёта...");
            // Проверка должна учитывать актуальные данные, даже если для периода ранее использовался кэш аудита.
            var audit = await businessService.AuditArchiveCalculationAsync(period, cancellationToken, forceReload: true);
            hasArchive = audit.ArchiveFound;
            var pointAudit = audit.ArchiveFound && audit.PointStateChanges is null
                ? await businessService.AuditArchivePointStateAsync(period, cancellationToken)
                : null;
            var pointStateRows = pointAudit?.Rows ?? audit.PointStateChanges ?? [];
            var pointChanges = audit.Rows.Count(row => row.IsDifference && row.IsPointAccounting);
            var pointMeasurementDifferences = audit.Rows
                .Where(row => row.IsDifference && row.IsPointPeriodMeasurement)
                .ToList();
            var pointWarnings = pointStateRows.Count(row => row.IsWarning);
            var differences = audit.Rows.Count(row => row.IsDifference);
            var calculationDifferences = audit.Rows.Count(row => row.IsDifference && !row.IsPointPeriodMeasurement);
            var warnings = audit.Rows.Count(row => row.IsWarning) + pointWarnings;
            var hasDifferences = differences > 0;
            if (pointMeasurementDifferences.Count > 0)
            {
                AddMessage($"Расхождения показаний Energy/Power: {pointMeasurementDifferences.Count} полей в {pointMeasurementDifferences.Select(row => row.NodeId).Distinct().Count()} точках.");
                foreach (var row in pointMeasurementDifferences)
                    AddMessage(FormatPointMeasurementDifference(row));
            }
            else if (audit.ArchiveFound)
            {
                AddMessage("Показания Energy/Power точек совпадают с архивом.");
            }

            CompleteStage(audit.ArchiveFound
                ? $"Архив найден; расхождений показаний Energy/Power: {pointMeasurementDifferences.Count}, расчётных расхождений: {calculationDifferences}, предупреждений: {warnings}."
                : "Архив за выбранный период не найден.");

            StartStage(4);
            var saveNewArchive = false;
            if (!audit.ArchiveFound && structureChoice != CalculationStructureChoice.CurrentTree)
            {
                Stop("Архив за выбранный период больше не найден. Повторно откройте формирование расчёта и выберите текущую структуру.");
                return null;
            }

            var recalculateArchived = structureChoice != CalculationStructureChoice.StoredArchive;
            if (!audit.ArchiveFound)
            {
                if (!await confirmAsync(
                        "Архив не найден",
                        $"Расчёт за {period.Label} {period.Date:yyyy-MM-dd} в архиве отсутствует. Сформировать и сохранить его?"))
                {
                    Stop("Расчёт не сформирован: архив отсутствует.");
                    return null;
                }

                saveNewArchive = true;
                CompleteStage("Выбрана текущая структура tree_schema; подтверждено формирование и сохранение нового архива.");
            }
            else
            {
                CompleteStage(structureChoice switch
                {
                    CalculationStructureChoice.CurrentTree => "Выбрана текущая структура tree_schema.",
                    CalculationStructureChoice.ArchivedTree => "Выбрана структура архива arch_tree_schema с пересчётом.",
                    _ => "Выбраны сохранённые значения архива без пересчёта."
                });
            }

            StartStage(5);
            AddMessage(saveNewArchive
                ? "Формирование нового архивного расчёта..."
                : structureChoice switch
                {
                    CalculationStructureChoice.CurrentTree => "Формирование по текущей структуре tree_schema...",
                    CalculationStructureChoice.ArchivedTree => "Пересчёт по структуре arch_tree_schema...",
                    _ => "Загрузка сохранённого архива без пересчёта..."
                });
            var workspaceTask = businessService.LoadWorkspaceDataAsync(
                period,
                cancellationToken,
                forceReload: true,
                recalculateArchived: recalculateArchived,
                saveNewArchive: saveNewArchive,
                structureChoice: structureChoice);
            var dailyMeasurementsTask = businessService.LoadDailyMeasurementsAsync(period, cancellationToken, forceReload: true);
            await Task.WhenAll(workspaceTask, dailyMeasurementsTask);
            var data = await workspaceTask;
            var dailyMeasurements = await dailyMeasurementsTask;

            CompleteStage($"Получено узлов: {data.Workspace.Count}; дневных измерений: {dailyMeasurements.Count}.");
            StartStage(6);
            CompleteStage($"Данные загружены, шаблонов: {data.Templates.Count}.");

            return new SteampowerCalculationWorkflowResult(
                data.Workspace,
                data.Templates,
                dailyMeasurements,
                structureChoice,
                recalculateArchived,
                saveNewArchive,
                hasArchive || saveNewArchive,
                hasDifferences,
                differences,
                pointChanges,
                warnings,
                deletedArchiveRows,
                periodCacheCleared);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            var failureMessage = deletedArchiveRows.HasValue && !periodCacheCleared
                ? $"Архив удалён из базы ({deletedArchiveRows} строк), но кеш не очищен: {exception.Message}"
                : $"Ошибка формирования расчёта: {exception.Message}";
            Report(SteampowerCalculationProgressKind.StageFailed, failureMessage);
            return null;
        }
    }

    private static string FormatPointMeasurementDifference(CalculationAuditRow row)
    {
        var field = row.Field switch
        {
            "PowerProfile" => "профиль power за период",
            "PowerStart" => "граничное energy перед power-периодом",
            "PowerEnd" => "граничное energy после power-периода",
            "EnergyStart" => "начальное energy",
            "EnergyEnd" => "конечное energy",
            _ => row.Field
        };
        var archived = row.ArchivedValue?.ToString("0.########") ?? "∅";
        var current = row.RecalculatedValue?.ToString("0.########") ?? "∅";
        return $"Точка {row.NodeId} «{row.NodeName}»: {field}; архив {archived}, текущая БД {current}.";
    }
}