using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Abstractions;

/// <summary>Оркестрирует проверку архива, подтверждения и загрузку расчётных данных.</summary>
/// <remarks>Не зависит от UI: подтверждения и обновления прогресса предоставляются вызывающей стороной.</remarks>
public interface ISteampowerCalculationWorkflowService
{
    Task SetArchiveFrozenAsync(ReportPeriod period, bool frozen, CancellationToken cancellationToken);
    /// <summary>Упорядоченный список этапов, отображаемый клиентом до запуска сценария.</summary>
    IReadOnlyList<string> Stages { get; }

    /// <summary>Запускает сценарий расчёта выбранного периода.</summary>
    /// <param name="period">Нормализованный отчётный период.</param>
    /// <param name="replaceArchive">Предложить замену архива после расчёта по текущей структуре.</param>
    /// <param name="structureChoice">Источник структуры, выбранный пользователем до начала расчёта.</param>
    /// <param name="confirmAsync">Асинхронный запрос подтверждения; реализацию предоставляет клиент.</param>
    /// <param name="reportProgress">Получатель событий этапов и сообщений сценария.</param>
    /// <param name="cancellationToken">Токен отмены операций бизнес-сервисов.</param>
    /// <returns>Результат для отображения либо <see langword="null"/>, если пользователь отказался, сценарий остановлен или бизнес-операция завершилась ошибкой.</returns>
    Task<SteampowerCalculationWorkflowResult?> RunAsync(
        ReportPeriod period,
        bool replaceArchive,
        CalculationStructureChoice structureChoice,
        Func<string, string, Task<bool>> confirmAsync,
        Action<SteampowerCalculationProgress> reportProgress,
        CancellationToken cancellationToken = default);

    Task<SteampowerPeriodPrecheckResult> PrecheckPeriodAsync(ReportPeriod period, CancellationToken cancellationToken = default);
    Task<Guid> StartOperationAsync(
        ReportPeriod period,
        CalculationStructureChoice? structureChoice,
        bool replaceArchive,
        CancellationToken cancellationToken = default);
    Task<SteampowerCalculationWorkflowResult?> GetOperationStatusAsync(Guid operationId, CancellationToken cancellationToken = default);
    Task<bool> ConfirmOperationAsync(Guid operationId, bool accepted, CancellationToken cancellationToken = default);
    Task<bool> CancelOperationAsync(Guid operationId, CancellationToken cancellationToken = default);
}
