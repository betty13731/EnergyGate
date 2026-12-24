using CommunityToolkit.Mvvm.Messaging.Messages;
using EnergyGate.Clients.Common.Abstractions.Interfaces.Steampower;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Clients.Common.Models.Steampower;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;
using EnergyGate.Core.Domen.Contracts;

namespace EnergyGate.Clients.Common.Messages.Steampower;

public class RunCalculationWorkflowRequest(
    string title,
    IReadOnlyList<string> stages,
    SteampowerPeriodPrecheckResult precheck,
    bool publish,
    Func<ICalculationWorkflowSession, Task> workflow) : AsyncRequestMessage<bool>
{
    public string Title { get; } = title;
    public IReadOnlyList<string> Stages { get; } = stages;
    public SteampowerPeriodPrecheckResult Precheck { get; } = precheck;
    public bool Publish { get; } = publish;
    public Func<ICalculationWorkflowSession, Task> Workflow { get; } = workflow;
}

/// <summary>
/// Асинхронный запрос на загрузку и расчёт периода Steampower через шину сообщений.
/// Не объявляется sealed согласно регламенту проекта.
/// </summary>
public class SteampowerLoadPeriodRequest(
    ReportPeriod period,
    SteampowerPeriodPrecheckResult precheck,
    bool publish,
    bool unifiedCalculation = false)
    : AsyncRequestMessage<SteampowerLoadPeriodResult?>
{
    public ReportPeriod Period { get; } = period;
    public SteampowerPeriodPrecheckResult Precheck { get; } = precheck;
    public bool Publish { get; } = publish;
    public bool UnifiedCalculation { get; } = unifiedCalculation;
}

public class SteampowerPeriodPrecheckRequest(ReportPeriod period)
    : AsyncRequestMessage<SteampowerPeriodPrecheckResult>
{
    public ReportPeriod Period { get; } = period;
}

/// <summary>
/// Сообщение о ходе выполнения этапа расчёта Steampower (для ProgressBar, лога, статуса).
/// </summary>
public record SteampowerWorkflowProgressMessage(
    string StageName,
    int StageIndex,
    int TotalStages,
    string Details,
    bool IsCompleted = false,
    bool IsFailed = false);

/// <summary>
/// Результат выполнения расчёта и формирования данных для представлений клиента.
/// </summary>
public class SteampowerLoadPeriodResult
{
    public ReportPeriod Period { get; init; } = null!;
    public IReadOnlyList<WorkspaceNodeModel> RawWorkspace { get; init; } = [];
    public IReadOnlyList<WorkspaceNodeModel> UnifiedWorkspace { get; init; } = [];
    public IReadOnlyList<TemplateNodeModel> Templates { get; init; } = [];
    public IReadOnlyList<DailyMeasurementDto> DailyMeasurements { get; init; } = [];
    public bool HasArchive { get; init; }
    public DateTime? DateF { get; init; }
    public bool IsFrozen { get; init; }
    public CalculationStructureChoice StructureChoice { get; init; }
    public bool SaveNewArchive { get; init; }
    public CalculationAuditReport? Audit { get; init; }
    public int Differences { get; init; }
    public int PointChanges { get; init; }
    public int Warnings { get; init; }
    public string SummaryMessage { get; init; } = string.Empty;
}

public class CheckDatabaseAvailabilityRequest
    : AsyncRequestMessage<IReadOnlyList<DatabaseAvailabilityDto>>
{
}

public class SteampowerGetVirtualPortsRequest
    : AsyncRequestMessage<IReadOnlyList<VirtualPortDto>>
{
}

public class SteampowerCheckPortsAvailabilityRequest(Guid checkId) : AsyncRequestMessage<bool>
{
    public Guid CheckId { get; } = checkId;
}

public class SteampowerGetPortCountersRequest(int portId)
    : AsyncRequestMessage<IReadOnlyList<PortCounterDto>>
{
    public int PortId { get; } = portId;
}

public record SteampowerPortAvailabilityChangedMessage(Guid CheckId, int PortId, Status Status);

public class SteampowerPortCoordinatesRequest(
    int portId,
    PortCoordinatesAction action,
    SchematicPortCoordinates? schematicCoordinates = null)
    : AsyncRequestMessage<bool>
{
    public int PortId { get; } = portId;
    public PortCoordinatesAction Action { get; } = action;
    public SchematicPortCoordinates? SchematicCoordinates { get; } = schematicCoordinates;
}

public class LoadInputWorkspaceRequest(ReportPeriod period) : AsyncRequestMessage<InputWorkspace>
{
    public ReportPeriod Period { get; } = period;
}

public class SteampowerSaveInputRequest(int nodeId, DateTime date, double accounting, DataType data)
    : AsyncRequestMessage<bool>
{
    public int NodeId { get; } = nodeId;
    public DateTime Date { get; } = date;
    public double Accounting { get; } = accounting;
    public DataType Data { get; } = data;
}

public class SetArchiveFrozenRequest(ReportPeriod period, bool frozen) : AsyncRequestMessage<bool>
{
    public ReportPeriod Period { get; } = period;
    public bool Frozen { get; } = frozen;
}

public class SteampowerMoveTemplateNodeRequest(int nodeId, int newParentId)
    : AsyncRequestMessage<bool>
{
    public int NodeId { get; } = nodeId;
    public int NewParentId { get; } = newParentId;
}

public class SteampowerCreateTemplateNodeRequest(
    DocumentType documentType,
    int parentId,
    int? templateId,
    string name,
    ObjectType type,
    string sign,
    int? pointId,
    int? pointIdT,
    double? koe,
    string? code1C) : AsyncRequestMessage<TemplateNodeModel?>
{
    public DocumentType DocumentType { get; } = documentType;
    public int ParentId { get; } = parentId;
    public int? TemplateId { get; } = templateId;
    public string Name { get; } = name;
    public ObjectType Type { get; } = type;
    public string Sign { get; } = sign;
    public int? PointId { get; } = pointId;
    public int? PointIdT { get; } = pointIdT;
    public double? Koe { get; } = koe;
    public string? Code1C { get; } = code1C;
}

public class SteampowerUpdateTemplateNodeRequest(TemplateNodeModel node)
    : AsyncRequestMessage<bool>
{
    public TemplateNodeModel Node { get; } = node;
}

public class SteampowerGetTemplateNodeChildrenRequest(DocumentType documentType, int nodeId)
    : AsyncRequestMessage<IReadOnlyList<TemplateNodeModel>>
{
    public DocumentType DocumentType { get; } = documentType;
    public int NodeId { get; } = nodeId;
}

public class SteampowerDeleteTemplateNodeRequest(DocumentType documentType, int nodeId)
    : AsyncRequestMessage<bool>
{
    public DocumentType DocumentType { get; } = documentType;
    public int NodeId { get; } = nodeId;
}
