using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Clients.Common.Services;

internal class SteampowerCalculationWorkflowRunner(ISteampowerClientService businessService)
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
        ReportPeriod period,
        bool forceReload,
        ICalculationWorkflowSession session,
        Action<string> setMessage,
        Action<bool> setArchiveAvailability)
    {
        int? deletedArchiveRows = null;
        var periodCacheCleared = false;
        try
        {
            session.StartStage(Stages[0]);
            setMessage($"Выбран период: {period.Label} {period.Date:yyyy-MM-dd}.");
            session.CompleteStage($"Выбран период: {period.Label} {period.Date:yyyy-MM-dd}.");

            session.StartStage(Stages[1]);
            if (session.DeleteArchiveAndCache)
            {
                if (!await session.ConfirmAsync(
                        "Удаление архива и кеша",
                        $"Удалить строки arch_tree_schema, запись периода из archs и локальный кеш за {period.Label} {period.Date:yyyy-MM-dd}?"))
                {
                    setMessage("Формирование отменено: удаление архива не подтверждено.");
                    session.Stop("Формирование отменено: удаление архива не подтверждено.");
                    return null;
                }

                deletedArchiveRows = await businessService.DeleteArchiveTreeDataAsync(period);
                setArchiveAvailability(false);
                setMessage($"Удалено строк архива: {deletedArchiveRows}; запись периода из archs удалена.");
                session.CompleteStage($"Удалено строк архива: {deletedArchiveRows}; запись периода из archs удалена.");
            }
            else
            {
                session.CompleteStage("Удаление архива из базы не выбрано.");
            }

            session.StartStage(Stages[2]);
            if (session.DeleteArchiveAndCache)
            {
                await businessService.ClearPeriodCalculationCacheAsync(period);
                periodCacheCleared = true;
                setMessage("Кеш расчёта, сверки и дневных данных выбранного периода очищен.");
                session.CompleteStage("Кеш расчёта, сверки и дневных данных выбранного периода очищен.");
            }
            else
            {
                session.CompleteStage("Очистка кеша не выбрана.");
            }

            session.StartStage(Stages[3]);
            setMessage("Проверка архива и предварительного расчёта...");
            var audit = await businessService.AuditArchiveCalculationAsync(period, forceReload: forceReload);
            setArchiveAvailability(audit.ArchiveFound);
            var pointAudit = audit.ArchiveFound && audit.PointStateChanges is null
                ? await businessService.AuditArchivePointStateAsync(period)
                : null;
            var pointStateRows = pointAudit?.Rows ?? audit.PointStateChanges ?? [];
            var pointChanges = audit.Rows.Count(row => row.IsDifference && row.IsPointAccounting);
            var pointWarnings = pointStateRows.Count(row => row.IsWarning);
            var differences = audit.Rows.Count(row => row.IsDifference);
            var warnings = audit.Rows.Count(row => row.IsWarning) + pointWarnings;
            var hasDifferences = differences > 0;
            session.CompleteStage(
                audit.ArchiveFound
                    ? $"Архив найден; расхождений: {differences}, предупреждений: {warnings}."
                    : "Архив за выбранный период не найден.");

            session.StartStage(Stages[4]);
            var recalculateArchived = true;
            var saveNewArchive = false;
            if (!audit.ArchiveFound)
            {
                if (!await session.ConfirmAsync(
                        "Архив не найден",
                        $"Расчёт за {period.Label} {period.Date:yyyy-MM-dd} в архиве отсутствует. Сформировать и сохранить его?"))
                {
                    setMessage("Расчёт не сформирован: архив отсутствует.");
                    session.Stop("Расчёт не сформирован: архив отсутствует.");
                    return null;
                }

                saveNewArchive = true;
                session.CompleteStage("Подтверждено формирование и сохранение нового архива.");
            }
            else if (!hasDifferences)
            {
                var warningText = warnings > 0 ? $" Предупреждений по точкам: {warnings}." : string.Empty;
                var information = $"Расчёт за {period.Label} {period.Date:yyyy-MM-dd} совпадает с текущими данными.{warningText} Будет показан архивный снимок без пересчёта.";
                session.AddMessage(information);
                recalculateArchived = false;
                session.CompleteStage("Пересчёт не требуется; будет загружен архивный снимок.");
            }
            else
            {
                if (!await session.ConfirmAsync(
                        "Обнаружены расхождения",
                        $"В расчёте за {period.Label} {period.Date:yyyy-MM-dd} обнаружены расхождения: {differences} расчётных значений, включая {pointChanges} значений Accounting точек. Предупреждений: {warnings}. Переформировать данные по структуре архива?"))
                {
                    setMessage("Сохранённый расчёт не загружен: обнаружены расхождения, пересчёт отменён.");
                    session.Stop("Сохранённый расчёт не загружен: обнаружены расхождения, пересчёт отменён.");
                    return null;
                }

                session.CompleteStage("Подтверждён пересчёт по структуре архива.");
            }

            session.StartStage(Stages[5]);
            setMessage(saveNewArchive
                ? "Формирование нового архивного расчёта..."
                : recalculateArchived
                    ? "Пересчёт по структуре архива..."
                    : "Загрузка архивного снимка...");
            var refreshWorkspace = saveNewArchive
                || audit.PointStateChanges is null && recalculateArchived && pointChanges > 0;
            var workspaceTask = businessService.LoadWorkspaceDataAsync(
                period,
                forceReload: refreshWorkspace,
                recalculateArchived: recalculateArchived,
                saveNewArchive: saveNewArchive);
            var dailyMeasurementsTask = businessService.LoadDailyMeasurementsAsync(period, forceReload: true);
            await Task.WhenAll(workspaceTask, dailyMeasurementsTask);
            var data = await workspaceTask;
            var dailyMeasurements = await dailyMeasurementsTask;

            return new SteampowerCalculationWorkflowResult(
                data.Workspace,
                data.Templates,
                dailyMeasurements,
                recalculateArchived,
                saveNewArchive,
                hasDifferences,
                differences,
                pointChanges,
                warnings,
                deletedArchiveRows,
                periodCacheCleared);
        }
        catch (Exception exception)
        {
            var failureMessage = deletedArchiveRows.HasValue && !periodCacheCleared
                ? $"Архив удалён из базы ({deletedArchiveRows} строк), но кеш не очищен: {exception.Message}"
                : $"Ошибка формирования расчёта: {exception.Message}";
            setMessage(failureMessage);
            session.FailStage(failureMessage);
            return null;
        }
    }
}

internal record SteampowerCalculationWorkflowResult(
    IReadOnlyList<WorkspaceNodeModel> Workspace,
    IReadOnlyList<TemplateNodeModel> Templates,
    IReadOnlyList<DailyMeasurementModel> DailyMeasurements,
    bool RecalculateArchived,
    bool SaveNewArchive,
    bool HasDifferences,
    int Differences,
    int PointChanges,
    int Warnings,
    int? DeletedArchiveRows,
    bool PeriodCacheCleared);
