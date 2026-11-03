using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Common.Enums;
using EnergyGate.Clients.Common.Messages.Steampower;

namespace EnergyGate.Clients.Common.Services;

/// <summary>
/// Передаёт операции бизнес-слою и преобразует его DTO в клиентские модели.
/// Сервис не выполняет расчёты: он только передаёт команды и маппит результат.
/// </summary>
public class SteampowerClientService(
    ISteampowerBusinessService business,
    ITreeSchemaCrudService businessCrud,
    IVirtualPortService virtualPortService) : ISteampowerClientService
{
    public SteampowerLoadPeriodResult MapCalculationWorkflowResult(ReportPeriod period, SteampowerCalculationWorkflowResult result, string summaryMessage) =>
        SteampowerClientMapper.MapCalculationWorkflowResult(period, result, summaryMessage);

    public Task<IReadOnlyList<DatabaseAvailabilityDto>> CheckDatabaseAvailabilityAsync(CancellationToken cancellationToken = default) =>
        business.CheckDatabaseAvailabilityAsync(cancellationToken);

    public async Task<IReadOnlyList<VirtualPortDto>?> GetVirtualPortsAsync(CancellationToken cancellationToken = default) =>
        await virtualPortService.GetPortSummariesAsync(cancellationToken);

    public Task<IReadOnlyList<PortCounterDto>> GetPortCountersAsync(int portId, CancellationToken cancellationToken = default) =>
        virtualPortService.GetPortCountersAsync(portId, cancellationToken);

    public Task UpdatePortCoordinatesAsync(int portId, string coordinatesJson, CancellationToken cancellationToken = default) =>
        virtualPortService.UpdatePortCoordinates(portId, coordinatesJson, cancellationToken);

    public Task ClearPortGeographicCoordinatesAsync(int portId, CancellationToken cancellationToken = default) =>
        virtualPortService.ClearPortGeographicCoordinates(portId, cancellationToken);

    public Task UpdatePortSchematicCoordinatesAsync(int portId, SchematicPortCoordinatesDto coordinates, CancellationToken cancellationToken = default) =>
        virtualPortService.UpdatePortSchematicCoordinates(portId, coordinates, cancellationToken);

    public Task ClearPortSchematicCoordinatesAsync(int portId, CancellationToken cancellationToken = default) =>
        virtualPortService.ClearPortSchematicCoordinates(portId, cancellationToken);

    public Task<bool> ArchiveExistsAsync(ReportPeriod period, CancellationToken cancellationToken = default) =>
        business.ArchiveExistsAsync(period, cancellationToken);

    public Task<SteampowerPeriodPrecheckResult> PrecheckPeriodAsync(ReportPeriod period, CancellationToken cancellationToken = default) =>
        business.PrecheckPeriodAsync(period, cancellationToken);

    public async Task<CalculationAuditReport> AuditArchiveCalculationAsync(ReportPeriod period, CancellationToken ct = default, bool forceReload = false)
    {
        return await business.AuditArchiveCalculationAsync(period, ct, forceReload);
    }

    public Task<PointStateAuditReport> AuditArchivePointStateAsync(ReportPeriod period, CancellationToken ct = default) =>
        business.AuditArchivePointStateAsync(period, ct);

    public async Task<(IReadOnlyList<WorkspaceNodeModel> Workspace, IReadOnlyList<TemplateNodeModel> Templates)> LoadWorkspaceDataAsync(ReportPeriod period, CancellationToken ct = default, bool forceReload = false, bool recalculateArchived = true, bool saveNewArchive = true, CalculationStructureChoice structureChoice = CalculationStructureChoice.ArchivedTree)
    {
        var result = await business.LoadWorkspaceDataAsync(period, ct, forceReload, recalculateArchived, saveNewArchive, structureChoice);
        return (result.Workspace.Select(SteampowerClientMapper.ToWorkspaceModel).ToList(), result.Templates.Select(SteampowerClientMapper.ToTemplateModel).ToList());
    }

    public async Task<IReadOnlyList<DailyMeasurementModel>> LoadDailyMeasurementsAsync(ReportPeriod period, CancellationToken ct = default, bool forceReload = false)
    {
        return (await business.LoadDailyMeasurementsAsync(period, ct, forceReload))
            .Select(SteampowerClientMapper.ToDailyMeasurementModel)
            .ToList();
    }
    public Task SaveArchiveTreeAsync(IReadOnlyList<WorkspaceNodeModel> nodes, ReportPeriod period, CancellationToken ct = default) =>
        business.SaveArchiveTreeAsync(nodes.Select(SteampowerClientMapper.ToDto).ToList(), period, ct);

    public Task<int> DeleteArchiveTreeAsync(ReportPeriod period, CancellationToken ct = default) =>
        business.DeleteArchiveTreeAsync(period, ct);

    public Task<int> DeleteArchiveTreeDataAsync(ReportPeriod period, CancellationToken ct = default) =>
        business.DeleteArchiveTreeDataAsync(period, ct);

    public Task ClearPeriodCalculationCacheAsync(ReportPeriod period, CancellationToken ct = default) =>
        business.ClearPeriodCalculationCacheAsync(period, ct);

    public async Task<TemplateNodeModel?> CreateTemplateNodeAsync(DocumentType documentType, int parentId, int? sourceNodeId, string name, ObjectType type, string sign, int? typeId, int? typeIdT, double? koe, string? code1C = null, CancellationToken ct = default)
    {
        var result = await businessCrud.CreateAsync(new CreateTreeSchemaDto
        {
            DocId = documentType, ParentId = parentId, SourceNodeId = sourceNodeId, Name = name, Type = type,
            Sign = sign switch { "+" => "in", "-" => "out", "__" => "spr", _ => string.Empty },
            TypeId = typeId, TypeIdT = typeIdT, Koe = koe, Kod1C = string.IsNullOrWhiteSpace(code1C) ? null : code1C
        }, ct);
        return SteampowerClientMapper.ToTemplateModel(new MeasurementNodeDto
        {
            Id = result.Id, ParentId = result.Parent ?? 0, DocId = result.DocId, Name = result.Name,
            Type = result.Type, TypeId = result.TypeId ?? 0, TypeIdT = result.TypeIdT ?? 0, Sign = sign, Code1C = result.Kod1C ?? string.Empty, Koe = result.Koe
        });
    }
    public async Task UpdateTemplateNodeAsync(TemplateNodeModel node, CancellationToken ct = default)
    {
        var current = await businessCrud.GetByIdAsync(node.Id, ct);
        if (current is null) throw new InvalidOperationException($"Шаблонный узел {node.Id} не найден.");
        var result = await businessCrud.UpdateAsync(new UpdateTreeSchemaDto
        {
            DocId = node.DocId, Id = node.Id, ParentId = node.ParentId, Name = node.Name, Type = node.Type,
            Sign = node.Sign switch { "+" => "in", "-" => "out", "__" => "spr", _ => null },
            TypeId = node.TypeId == 0 ? null : node.TypeId, TypeIdT = node.TypeIdT == 0 ? null : node.TypeIdT, Koe = node.Koe,
            Tag = node.Tag, IsChart = current.IsChart, Kod1C = string.IsNullOrWhiteSpace(node.Code1C) ? null : node.Code1C
        }, ct);
        if (result is null) throw new InvalidOperationException($"Шаблонный узел {node.Id} не найден.");
    }
    public async Task<bool> DeleteTemplateNodeAsync(DocumentType documentType, int id, CancellationToken ct = default)
    {
        var deleted = await businessCrud.DeleteAsync(documentType, id, ct);
        return deleted;
    }
    public async Task<IReadOnlyList<TemplateNodeModel>> GetTemplateNodeChildrenAsync(DocumentType documentType, int parentId, CancellationToken ct = default) =>
        (await businessCrud.GetChildrenAsync(documentType, parentId, ct)).Select(item => SteampowerClientMapper.ToTemplateModel(new MeasurementNodeDto
        {
            Id = item.Id, ParentId = item.Parent ?? 0, DocId = item.DocId, Name = item.Name, Type = item.Type,
            TypeId = item.TypeId ?? 0, TypeIdT = item.TypeIdT ?? 0, Sign = SteampowerClientMapper.ToDisplaySign(item.Sign),
            Code1C = item.Kod1C ?? string.Empty, Koe = item.Koe
        })).ToList();
    public async Task SaveInputAsync(int id, DateTime date, double value, DataType data, CancellationToken ct = default)
    {
        await business.SaveInputAsync(id, date, value, data, ct);
    }
    public async Task MoveTemplateNodeAsync(int id, int parentId, CancellationToken ct = default)
    {
        var current = await businessCrud.GetByIdAsync(id, ct);
        if (current is null) throw new InvalidOperationException($"Шаблонный узел {id} не найден.");
        await businessCrud.UpdateAsync(new UpdateTreeSchemaDto
        {
            DocId = current.DocId, Id = current.Id, ParentId = parentId, Name = current.Name, Type = current.Type,
            Sign = current.Sign, TypeId = current.TypeId, TypeIdT = current.TypeIdT,
            Koe = current.Koe, Tag = current.Tag, IsChart = current.IsChart, Kod1C = current.Kod1C
        }, ct);
    }

}
