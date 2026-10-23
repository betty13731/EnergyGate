using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;

namespace EnergyGate.Clients.Common.Services;

/// <summary>
/// Преобразует DTO бизнес-слоя в модели, безопасные для использования WPF.
/// Сервис не выполняет расчёты: он только передаёт команды и маппит результат.
/// </summary>
public class SteampowerClientService(ISteampowerBusinessService business, ITreeSchemaCrudService businessCrud) : ISteampowerClientService
{
    public Task<IReadOnlyList<DatabaseAvailabilityDto>> CheckDatabaseAvailabilityAsync(CancellationToken cancellationToken = default) =>
        business.CheckDatabaseAvailabilityAsync(cancellationToken);
    public async Task<CalculationAuditReport> AuditArchiveCalculationAsync(ReportPeriod period, CancellationToken ct = default, bool forceReload = false)
    {
        return await business.AuditArchiveCalculationAsync(period, ct, forceReload);
    }

    public Task<PointStateAuditReport> AuditArchivePointStateAsync(ReportPeriod period, CancellationToken ct = default) =>
        business.AuditArchivePointStateAsync(period, ct);

    public async Task<(IReadOnlyList<WorkspaceNodeModel> Workspace, IReadOnlyList<TemplateNodeModel> Templates)> LoadWorkspaceDataAsync(ReportPeriod period, CancellationToken ct = default, bool forceReload = false, bool recalculateArchived = true, bool saveNewArchive = true)
    {
        var result = await business.LoadWorkspaceDataAsync(period, ct, forceReload, recalculateArchived, saveNewArchive);
        return (result.Workspace.Select(ToWorkspaceModel).ToList(), result.Templates.Select(ToTemplateModel).ToList());
    }

    public async Task<IReadOnlyList<DailyMeasurementModel>> LoadDailyMeasurementsAsync(ReportPeriod period, CancellationToken ct = default, bool forceReload = false)
    {
        return (await business.LoadDailyMeasurementsAsync(period, ct, forceReload))
            .Select(row => new DailyMeasurementModel
            {
                DeviceId = row.DeviceId,
                Address = row.Address,
                Name = row.Name,
                Data = row.Data,
                Date = row.Date,
                StartValue = row.StartValue,
                EndValue = row.EndValue,
                ArchiveProfile = row.ArchiveProfile,
                ConstantValue = row.ConstantValue,
                Coefficient = row.Coefficient,
                Klf = row.Klf,
                ComPort = row.ComPort,
                PeriodTotal = row.PeriodTotal,
                MeterConsumption = row.MeterConsumption,
                KlfConsumption = row.KlfConsumption,
                Difference = row.Difference,
                AccountingValue = row.AccountingValue,
                CalculatedConsumption = row.CalculatedConsumption,
                ConstantPerHour = row.ConstantPerHour
            })
            .ToList();
    }
    public async Task SaveNodeAsync(NodeModel node, ReportPeriod period, CancellationToken ct = default)
    {
        await business.SaveNodeAsync(ToDto(node), period, ct);
    }
    public Task SaveArchiveTreeAsync(IReadOnlyList<WorkspaceNodeModel> nodes, ReportPeriod period, CancellationToken ct = default) =>
        business.SaveArchiveTreeAsync(nodes.Select(ToDto).ToList(), period, ct);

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
        return ToTemplateModel(new MeasurementNodeDto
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
        (await businessCrud.GetChildrenAsync(documentType, parentId, ct)).Select(item => ToTemplateModel(new MeasurementNodeDto
        {
            Id = item.Id, ParentId = item.Parent ?? 0, DocId = item.DocId, Name = item.Name, Type = item.Type,
            TypeId = item.TypeId ?? 0, TypeIdT = item.TypeIdT ?? 0, Sign = ToDisplaySign(item.Sign),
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

    private static TemplateNodeModel ToTemplateModel(MeasurementNodeDto source) => new()
    {
        Id = source.Id, ParentId = source.ParentId, DocId = source.DocId, Level = source.Level,
        Name = source.Name, ArchivePointName = source.ArchivePointName, Caption = source.Caption, Type = source.Type, Address = source.Address,
        Sign = source.Sign, TypeId = source.TypeId, TypeIdT = source.TypeIdT, DevOrder = source.DevOrder,
        Code1C = source.Code1C, Tag = source.Tag, Koe = source.Koe
    };

    private static string ToDisplaySign(string? sign) => sign switch { "in" => "+", "out" => "-", "spr" => "__", _ => sign ?? string.Empty };

    private static WorkspaceNodeModel ToWorkspaceModel(MeasurementNodeDto source) => new()
    {
        Id = source.Id, ParentId = source.ParentId, DocId = source.DocId, Level = source.Level,
        Name = source.Name, ArchivePointName = source.ArchivePointName, Caption = source.Caption, Type = source.Type, Address = source.Address,
        Sign = source.Sign, TypeId = source.TypeId, TypeIdT = source.TypeIdT, Code1C = source.Code1C, Data = source.Data,
        Auto = source.Auto, ComPort = source.ComPort, Tag = source.Tag, Koe = source.Koe, Klf = source.Klf,
        Ap1 = source.Ap1, Ap2 = source.Ap2, Ap3 = source.Ap3, ApC = source.ApC, Cnst = source.Cnst,
        Calculated = source.Calculated, ReportValue = source.ReportValue, TotalValue = source.TotalValue,
        SppDetailValue = source.SppDetailValue, SppTotalValue = source.SppTotalValue,
        Coefficient = source.Coefficient, Accounting = source.Accounting, Ap = source.Ap,
        ApP = source.ApP, ApPPlus = source.ApPPlus, ApPMinus = source.ApPMinus, BalP = source.BalP
    };

    private static MeasurementNodeDto ToDto(NodeModel source)
    {
        var dto = new MeasurementNodeDto
        {
            Id = source.Id, ParentId = source.ParentId, DocId = source.DocId, Level = source.Level,
            Name = source.Name, Caption = source.Caption, Type = source.Type, Address = source.Address,
            Sign = source.Sign, TypeId = source.TypeId, TypeIdT = source.TypeIdT, DevOrder = source.DevOrder,
            Code1C = source.Code1C, Tag = source.Tag, Koe = source.Koe
        };
        if (source is WorkspaceNodeModel workspace)
        {
            dto.Data = workspace.Data; dto.Auto = workspace.Auto; dto.ComPort = workspace.ComPort;
            dto.Klf = workspace.Klf; dto.Ap1 = workspace.Ap1; dto.Ap2 = workspace.Ap2; dto.Ap3 = workspace.Ap3;
            dto.ApC = workspace.ApC; dto.Cnst = workspace.Cnst; dto.Calculated = workspace.Calculated;
            dto.ReportValue = workspace.ReportValue; dto.TotalValue = workspace.TotalValue;
            dto.SppDetailValue = workspace.SppDetailValue; dto.SppTotalValue = workspace.SppTotalValue;
            dto.Coefficient = workspace.Coefficient; dto.Accounting = workspace.Accounting;
            dto.Ap = workspace.Ap; dto.ApP = workspace.ApP; dto.ApPPlus = workspace.ApPPlus; dto.ApPMinus = workspace.ApPMinus; dto.BalP = workspace.BalP;
        }
        return dto;
    }
}
