using EnergyGate.Clients.Common.Abstractions.Interfaces;

namespace EnergyGate.Clients.Common.Abstractions.Interfaces.Steampower;

public interface IDialogService : IReportFileDialogService, IReportPreviewService,
    IPointStateAuditDialogService, ICalculationWorkflowDialogService, ITemplateNodeEditorService,
    IGenericDialogService
{
}
