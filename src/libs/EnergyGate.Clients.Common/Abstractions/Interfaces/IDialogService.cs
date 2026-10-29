namespace EnergyGate.Clients.Common.Abstractions.Interfaces;

public interface IGenericDialogService
{
    Task<bool?> ShowDialogAsync(IDialogViewModel viewModel);
}

public interface IDialogService : IReportFileDialogService, ISteampowerReportPreviewService,
    IPointStateAuditDialogService, ICalculationWorkflowDialogService, ITemplateNodeEditorService,
    IGenericDialogService
{
}
