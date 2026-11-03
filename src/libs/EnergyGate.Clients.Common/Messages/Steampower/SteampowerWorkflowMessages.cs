using CommunityToolkit.Mvvm.Messaging.Messages;
using EnergyGate.Common.Abstractions;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Clients.Common.Messages.Steampower;

/// <summary>
/// Асинхронный запрос на загрузку и расчёт периода Steampower через шину сообщений.
/// Не объявляется sealed согласно регламенту проекта.
/// </summary>
public class SteampowerLoadPeriodRequest(
    ReportPeriod period,
    bool forceReload,
    SteampowerPeriodPrecheckResult precheck)
    : AsyncRequestMessage<SteampowerLoadPeriodResult?>
{
    public ReportPeriod Period { get; } = period;
    public bool ForceReload { get; } = forceReload;
    public SteampowerPeriodPrecheckResult Precheck { get; } = precheck;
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
    public IReadOnlyList<TemplateNodeModel> Templates { get; init; } = [];
    public IReadOnlyList<DailyMeasurementModel> DailyMeasurements { get; init; } = [];
    public bool HasArchive { get; init; }
    public CalculationStructureChoice StructureChoice { get; init; }
    public bool RecalculateArchived { get; init; }
    public bool SaveNewArchive { get; init; }
    public bool HasDifferences { get; init; }
    public int Differences { get; init; }
    public int PointChanges { get; init; }
    public int Warnings { get; init; }
    public int? DeletedArchiveRows { get; init; }
    public bool PeriodCacheCleared { get; init; }
    public string SummaryMessage { get; init; } = string.Empty;
}

public class CheckDatabaseAvailabilityRequest
    : AsyncRequestMessage<IReadOnlyList<DatabaseAvailabilityDto>>
{
}

public class SteampowerGetVirtualPortsRequest
    : AsyncRequestMessage<IReadOnlyList<VirtualPortDto>?>
{
}

public class SteampowerGetPortCountersRequest(int portId)
    : AsyncRequestMessage<IReadOnlyList<PortCounterDto>>
{
    public int PortId { get; } = portId;
}

public record SteampowerCheckPortAvailabilityMessage(Guid CheckId, int PortId, string Address);

public record SteampowerPortAvailabilityChangedMessage(Guid CheckId, int PortId, ObjectStatus Status);

public enum PortCoordinatesAction
{
    SetGeographic,
    ClearGeographic,
    SetSchematic,
    ClearSchematic
}

public class SteampowerPortCoordinatesRequest(
    int portId,
    PortCoordinatesAction action,
    string? coordinatesJson = null,
    SchematicPortCoordinatesDto? schematicCoordinates = null)
    : AsyncRequestMessage<bool>
{
    public int PortId { get; } = portId;
    public PortCoordinatesAction Action { get; } = action;
    public string? CoordinatesJson { get; } = coordinatesJson;
    public SchematicPortCoordinatesDto? SchematicCoordinates { get; } = schematicCoordinates;
}

public class ClearCalculationCacheRequest : AsyncRequestMessage<bool>
{
}

public class SteampowerAuditPointStateRequest(ReportPeriod period)
    : AsyncRequestMessage<PointStateAuditReport>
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

public class SteampowerSaveArchiveTreeRequest(IReadOnlyList<WorkspaceNodeModel> nodes, ReportPeriod period)
    : AsyncRequestMessage<bool>
{
    public IReadOnlyList<WorkspaceNodeModel> Nodes { get; } = nodes;
    public ReportPeriod Period { get; } = period;
}

public class SteampowerDeleteArchiveTreeRequest(ReportPeriod period)
    : AsyncRequestMessage<int>
{
    public ReportPeriod Period { get; } = period;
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
