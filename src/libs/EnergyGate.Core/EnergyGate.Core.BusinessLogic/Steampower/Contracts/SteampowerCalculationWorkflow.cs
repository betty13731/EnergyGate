using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Contracts;

/// <summary>Описывает наличие архива и кэшированных данных до расчёта периода.</summary>
public record SteampowerPeriodPrecheckResult(
    bool HasArchiveInDatabase,
    bool HasArchivedWorkspaceInCache,
    bool HasPeriodCache,
    bool IsFrozen = false)
{
    public DateTime? DateF { get; init; }
    public bool CanUseArchivedStructures => HasArchiveInDatabase;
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
public record InputWorkspace(IReadOnlyList<MeasurementNodeDto> Points, CalculationAuditReport Audit);

public record SteampowerCalculationWorkflowResult(
    IReadOnlyList<MeasurementNodeDto> Workspace,
    IReadOnlyList<MeasurementNodeDto> Templates,
    IReadOnlyList<DailyMeasurementDto> DailyMeasurements,
    CalculationStructureChoice StructureChoice,
    bool SaveNewArchive,
    bool HasArchive,
    int Differences,
    int PointChanges,
    int Warnings,
    int? DeletedArchiveRows,
    bool PeriodCacheCleared)
{
    public DateTime? DateF { get; init; }
    public bool IsFrozen { get; init; }
    public Guid OperationId { get; init; }
    public string OperationState { get; init; } = "Succeeded";
    public IReadOnlyList<SteampowerCalculationProgress> Progress { get; init; } = [];
    public CalculationAuditReport? Audit { get; init; }
    public string? ConfirmationTitle { get; init; }
    public string? ConfirmationMessage { get; init; }
    public string? ErrorMessage { get; init; }
    public IReadOnlyList<MeasurementNodeDto> UnifiedWorkspace { get; init; } = [];
}
