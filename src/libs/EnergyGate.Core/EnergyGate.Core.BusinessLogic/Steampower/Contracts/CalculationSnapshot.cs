using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;

namespace EnergyGate.Core.BusinessLogic.Steampower;

/// <summary>Контекст одного запуска: загруженные входные данные и отдельно результат сверки.</summary>
public class CalculationSnapshot
{
    public CalculationSnapshot(ReportPeriod period, CalculationStructureChoice structureChoice, bool archiveFound)
    {
        Period = period;
        StructureChoice = structureChoice;
        ArchiveFound = archiveFound;
    }

    public ReportPeriod Period { get; }
    public CalculationStructureChoice StructureChoice { get; }
    public bool ArchiveFound { get; }
    internal bool UnifiedCalculation { get; set; }
    public DateTime? DateF { get; init; }
    public bool IsFrozen { get; init; }
    public IReadOnlyList<MeasurementNodeDto> ArchivedWorkspace { get; set; } = [];
    public IReadOnlyList<MeasurementNodeDto>? CurrentWorkspace { get; set; }
    public IReadOnlyList<MeasurementNodeDto> Templates { get; set; } = [];
    public IReadOnlyList<SteampowerDevicePoint> DevicePoints { get; internal set; } = [];
    public CalculationReadings Readings { get; internal set; } = new([], [], [], [], [], []);
    public bool MeasurementsLoaded { get; set; }
    public CalculationReconciliation? Reconciliation { get; set; }
}

public class CalculationReconciliation(
    IReadOnlyList<MeasurementNodeDto> calculatedWorkspace,
    IReadOnlyList<PointStateAuditRow> pointStateChanges,
    bool hasCalculationChanges,
    IReadOnlyList<CalculationAuditRow> rows)
{
    public IReadOnlyList<MeasurementNodeDto> CalculatedWorkspace { get; } = calculatedWorkspace;
    public IReadOnlyList<PointStateAuditRow> PointStateChanges { get; } = pointStateChanges;
    public bool HasCalculationChanges { get; } = hasCalculationChanges;
    public IReadOnlyList<CalculationAuditRow> Rows { get; } = rows;
}
