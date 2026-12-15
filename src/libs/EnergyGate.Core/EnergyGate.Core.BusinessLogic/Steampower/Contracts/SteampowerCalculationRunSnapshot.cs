using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;

namespace EnergyGate.Core.BusinessLogic.Steampower;

/// <summary>Контекст одного запуска: загруженные входные данные и отдельно результат сверки.</summary>
public class SteampowerCalculationRunSnapshot
{
    public SteampowerCalculationRunSnapshot(ReportPeriod period, CalculationStructureChoice structureChoice, bool archiveFound)
    {
        Period = period;
        StructureChoice = structureChoice;
        ArchiveFound = archiveFound;
    }

    public ReportPeriod Period { get; }
    public CalculationStructureChoice StructureChoice { get; }
    public bool ArchiveFound { get; }
    public IReadOnlyList<MeasurementNodeDto> ArchivedWorkspace { get; set; } = [];
    public IReadOnlyList<MeasurementNodeDto>? CurrentWorkspace { get; set; }
    public IReadOnlyList<MeasurementNodeDto> Templates { get; set; } = [];
    public IReadOnlyList<SteampowerDevicePoint> DevicePoints { get; internal set; } = [];
    public SteampowerCalculationRunReadings Readings { get; internal set; } = new([], [], [], [], [], []);
    public bool MeasurementsLoaded { get; set; }
    public SteampowerCalculationRunReconciliation? Reconciliation { get; set; }
}

public class SteampowerCalculationRunReconciliation(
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
