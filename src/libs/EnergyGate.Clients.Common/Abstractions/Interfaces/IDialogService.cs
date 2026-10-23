namespace EnergyGate.Clients.Common.Abstractions.Interfaces;

public interface IGenericDialogService
{
    bool? ShowDialog(IDialogViewModel viewModel);
}

public interface IDialogService : IReportFileDialogService, ISteampowerReportPreviewService,
    IPointStateAuditDialogService, ICalculationWorkflowDialogService, ITemplateNodeEditorService,
    IGenericDialogService
{
}
