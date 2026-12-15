using EnergyGate.Clients.Common.Models;
using EnergyGate.Clients.Common.Models.Steampower;
using EnergyGate.Clients.Common.Messages.Steampower;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Clients.Common.Services.Steampower;

internal static class ClientMapper
{
    internal static SteampowerLoadPeriodResult MapCalculationWorkflowResult(ReportPeriod period, SteampowerCalculationWorkflowResult result, string summaryMessage) => new()
    {
        Period = period,
        RawWorkspace = result.Workspace.Select(ToWorkspaceModel).ToList(),
        Templates = result.Templates.Select(ToTemplateModel).ToList(),
        DailyMeasurements = result.DailyMeasurements.Select(ToDailyMeasurementModel).ToList(),
        HasArchive = result.HasArchive,
        StructureChoice = result.StructureChoice,
        RecalculateArchived = result.StructureChoice != CalculationStructureChoice.StoredArchive,
        SaveNewArchive = result.SaveNewArchive,
        HasDifferences = result.Differences > 0,
        Differences = result.Differences,
        PointChanges = result.PointChanges,
        Warnings = result.Warnings,
        DeletedArchiveRows = result.DeletedArchiveRows,
        PeriodCacheCleared = result.PeriodCacheCleared,
        SummaryMessage = summaryMessage
    };

    internal static TemplateNodeModel ToTemplateModel(MeasurementNodeDto source) => new()
    {
        Id = source.Id, ParentId = source.ParentId, DocId = source.DocId, Level = source.Level,
        Name = source.Name, ArchivePointName = source.ArchivePointName, Caption = source.Caption, Type = source.Type, Address = source.Address,
        Sign = source.Sign, TypeId = source.TypeId, TypeIdT = source.TypeIdT, DevOrder = source.DevOrder,
        Code1C = source.Code1C, Tag = source.Tag, Koe = source.Koe
    };

    internal static DailyMeasurementModel ToDailyMeasurementModel(DailyMeasurementDto row) => new()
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
    };

    internal static string ToDisplaySign(string? sign) => sign switch { "in" => "+", "out" => "-", "spr" => "__", _ => sign ?? string.Empty };

    internal static WorkspaceNodeModel ToWorkspaceModel(MeasurementNodeDto source) => new()
    {
        Id = source.Id, ParentId = source.ParentId, DocId = source.DocId, Level = source.Level,
        Name = source.Name, ArchivePointName = source.ArchivePointName, Caption = source.Caption, Type = source.Type, Address = source.Address,
        Sign = source.Sign, TypeId = source.TypeId, TypeIdT = source.TypeIdT, DevOrder = source.DevOrder, Code1C = source.Code1C, Data = source.Data,
        Auto = source.Auto, ComPort = source.ComPort, Tag = source.Tag, Koe = source.Koe, Klf = source.Klf,
        Ap1 = source.Ap1, Ap2 = source.Ap2, Ap3 = source.Ap3, ApC = source.ApC, Cnst = source.Cnst,
        Calculated = source.Calculated, ReportValue = source.ReportValue, TotalValue = source.TotalValue,
        SppDetailValue = source.SppDetailValue, SppTotalValue = source.SppTotalValue,
        Coefficient = source.Coefficient, Accounting = source.Accounting, Ap = source.Ap,
        ApP = source.ApP, ApPPlus = source.ApPPlus, ApPMinus = source.ApPMinus, BalP = source.BalP
    };

    internal static MeasurementNodeDto ToDto(NodeModel source)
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
