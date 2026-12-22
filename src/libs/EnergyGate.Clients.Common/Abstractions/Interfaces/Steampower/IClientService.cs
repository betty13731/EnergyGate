using EnergyGate.Core.BusinessLogic.Steampower;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Clients.Common.Messages.Steampower;
using EnergyGate.Clients.Common.Models.Steampower;
using EnergyGate.Core.Domen.Contracts;

namespace EnergyGate.Clients.Common.Abstractions.Interfaces.Steampower;

/// <summary>Клиентский фасад Steampower между ViewModel и бизнес-слоем.</summary>
public interface IClientService
{
    SteampowerLoadPeriodResult MapCalculationWorkflowResult(ReportPeriod period, SteampowerCalculationWorkflowResult result, string summaryMessage);
    Task<IReadOnlyList<DatabaseAvailabilityDto>> CheckDatabaseAvailabilityAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<VirtualPortDto>> GetVirtualPortsAsync(CancellationToken cancellationToken = default);
    IAsyncEnumerable<VirtualPortAvailabilityDto> CheckVirtualPortAvailabilityAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PortCounterDto>> GetPortCountersAsync(int portId, CancellationToken cancellationToken = default);
    Task ApplyPortCoordinatesAsync(int portId, PortCoordinatesAction action, SchematicPortCoordinates? coordinates, CancellationToken cancellationToken = default);
    Task<SteampowerPeriodPrecheckResult> PrecheckPeriodAsync(ReportPeriod period, CancellationToken cancellationToken = default);
    Task<TemplateNodeModel?> CreateTemplateNodeAsync(DocumentType documentType, int parentId, int? sourceNodeId, string name, ObjectType type, string sign, int? typeId, int? typeIdT, double? koe, string? code1C = null, CancellationToken cancellationToken = default);
    Task UpdateTemplateNodeAsync(TemplateNodeModel node, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TemplateNodeModel>> GetTemplateNodeChildrenAsync(DocumentType documentType, int parentId, CancellationToken cancellationToken = default);
    Task<bool> DeleteTemplateNodeAsync(DocumentType documentType, int id, CancellationToken cancellationToken = default);
    Task<InputWorkspace> LoadInputWorkspaceAsync(ReportPeriod period, CancellationToken cancellationToken = default);
    Task SaveInputAsync(int id, DateTime date, double value, DataType data, CancellationToken cancellationToken = default);
    Task MoveTemplateNodeAsync(int id, int parentId, CancellationToken cancellationToken = default);
}
