using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Abstractions;

/// <summary>Выполняет просмотр или явный расчёт с публикацией и сообщает о ходе операции.</summary>
public interface ISteampowerCalculationWorkflowService
{
    Task SetArchiveFrozenAsync(ReportPeriod period, bool frozen, CancellationToken cancellationToken);
    /// <summary>Упорядоченный список этапов, отображаемый клиентом до запуска сценария.</summary>
    IReadOnlyList<string> Stages { get; }

    /// <summary>Запускает сценарий расчёта выбранного периода.</summary>
    /// <param name="period">Нормализованный отчётный период.</param>
    /// <param name="publish">Явная команда рассчитать и сохранить результат по выбранной структуре.</param>
    /// <param name="structureChoice">Источник структуры, выбранный пользователем до начала расчёта.</param>
    /// <param name="reportProgress">Получатель событий этапов и сообщений сценария.</param>
    /// <param name="cancellationToken">Токен отмены операций бизнес-сервисов.</param>
    /// <returns>Результат для отображения либо <see langword="null"/>, если сценарий остановлен или бизнес-операция завершилась ошибкой.</returns>
    Task<SteampowerCalculationWorkflowResult?> RunAsync(
        ReportPeriod period,
        bool publish,
        CalculationStructureChoice structureChoice,
        Action<SteampowerCalculationProgress> reportProgress,
        CancellationToken cancellationToken = default,
        bool unifiedCalculation = false);

    Task<SteampowerPeriodPrecheckResult> PrecheckPeriodAsync(ReportPeriod period, CancellationToken cancellationToken = default);
    Task<Guid> StartOperationAsync(
        ReportPeriod period,
        CalculationStructureChoice? structureChoice,
        bool publish,
        CancellationToken cancellationToken = default,
        bool unifiedCalculation = false);
    Task<SteampowerCalculationWorkflowResult?> GetOperationStatusAsync(Guid operationId, CancellationToken cancellationToken = default);
    Task<bool> CancelOperationAsync(Guid operationId, CancellationToken cancellationToken = default);
}
