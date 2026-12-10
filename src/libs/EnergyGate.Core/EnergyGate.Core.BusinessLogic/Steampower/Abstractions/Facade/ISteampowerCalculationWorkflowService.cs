using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Abstractions;

/// <summary>Оркестрирует проверку архива, подтверждения и загрузку расчётных данных.</summary>
/// <remarks>Не зависит от UI: подтверждения и обновления прогресса предоставляются вызывающей стороной.</remarks>
public interface ISteampowerCalculationWorkflowService
{
    /// <summary>Упорядоченный список этапов, отображаемый клиентом до запуска сценария.</summary>
    IReadOnlyList<string> Stages { get; }

    /// <summary>Запускает сценарий расчёта выбранного периода.</summary>
    /// <param name="period">Нормализованный отчётный период.</param>
    /// <param name="forceReload">Признак обновления, переданный инициатором; проверки и загрузки этого сценария выполняются с актуальными данными.</param>
    /// <param name="deleteArchiveAndCache">Выбрал ли пользователь удаление архива и очистку кэша перед запуском.</param>
    /// <param name="structureChoice">Источник структуры, выбранный пользователем до начала расчёта.</param>
    /// <param name="confirmAsync">Асинхронный запрос подтверждения; реализацию предоставляет клиент.</param>
    /// <param name="reportProgress">Получатель событий этапов и сообщений сценария.</param>
    /// <param name="businessService">Бизнес-сервис, полученный вызывающей стороной через единый gateway.</param>
    /// <param name="cancellationToken">Токен отмены операций бизнес-сервисов.</param>
    /// <returns>Результат для отображения либо <see langword="null"/>, если пользователь отказался, сценарий остановлен или бизнес-операция завершилась ошибкой.</returns>
    Task<SteampowerCalculationWorkflowResult?> RunAsync(
        ISteampowerBusinessService businessService,
        ReportPeriod period,
        bool forceReload,
        bool deleteArchiveAndCache,
        CalculationStructureChoice structureChoice,
        Func<string, string, Task<bool>> confirmAsync,
        Action<SteampowerCalculationProgress> reportProgress,
        CancellationToken cancellationToken = default);
}