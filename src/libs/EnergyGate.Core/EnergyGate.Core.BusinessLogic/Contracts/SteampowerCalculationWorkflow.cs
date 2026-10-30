using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Contracts;

/// <summary>Описывает наличие архива и кэшированных данных до расчёта периода.</summary>
public record SteampowerPeriodPrecheckResult(
    bool HasArchiveInDatabase,
    bool HasArchivedWorkspaceInCache,
    bool HasPeriodCache)
{
    public bool CanUseArchivedStructures => HasArchiveInDatabase;
    public bool CanDeleteArchiveAndCache => HasArchiveInDatabase || HasPeriodCache;
    public CalculationStructureChoice? DefaultStructureChoice =>
        HasArchiveInDatabase ? CalculationStructureChoice.StoredArchive : CalculationStructureChoice.CurrentTree;
}

/// <summary>Вид события, публикуемого бизнес-сценарием по мере выполнения расчёта.</summary>
public enum SteampowerCalculationProgressKind
{
    /// <summary>Начался новый этап.</summary>
    StageStarted,
    /// <summary>Этап завершён.</summary>
    StageCompleted,
    /// <summary>Этап завершился ошибкой.</summary>
    StageFailed,
    /// <summary>Информационное сообщение сценария.</summary>
    Message,
    /// <summary>Сценарий остановлен без результата, например после отказа пользователя.</summary>
    Stopped
}

/// <summary>Событие хода выполнения бизнес-сценария, не зависящее от конкретного UI.</summary>
/// <param name="StageName">Название текущего этапа.</param>
/// <param name="StageIndex">Нулевой индекс этапа в списке этапов сценария.</param>
/// <param name="TotalStages">Общее количество этапов.</param>
/// <param name="Details">Текст сообщения или итог этапа.</param>
/// <param name="Kind">Тип события.</param>
public record SteampowerCalculationProgress(
    string StageName,
    int StageIndex,
    int TotalStages,
    string Details,
    SteampowerCalculationProgressKind Kind);

/// <summary>Данные расчёта и итоги аудита, необходимые клиенту для формирования представлений.</summary>
public record SteampowerCalculationWorkflowResult(
    IReadOnlyList<MeasurementNodeDto> Workspace,
    IReadOnlyList<MeasurementNodeDto> Templates,
    IReadOnlyList<DailyMeasurementDto> DailyMeasurements,
    CalculationStructureChoice StructureChoice,
    bool RecalculateArchived,
    bool SaveNewArchive,
    bool HasArchive,
    bool HasDifferences,
    int Differences,
    int PointChanges,
    int Warnings,
    int? DeletedArchiveRows,
    bool PeriodCacheCleared);