using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Clients.Common.ViewModels.Steampower;

namespace Steampower.Wpf.Services;

public class SteampowerUiServices(
    ISteampowerReportExportService exportService,
    EmailReportService emailService,
    IDialogService dialogService) : ISteampowerUiServices
{
    public void ExportReport(string filePath, string sheetName, IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string>> rows) =>
        exportService.ExportReport(filePath, sheetName, headers, rows);

    public void ExportPoints(string filePath, IEnumerable<WorkspaceNodeViewModel> points, IEnumerable<DailyMeasurementViewModel> dailyRows) =>
        exportService.ExportPoints(filePath, points, dailyRows);

    public void ExportTemplate(string filePath, string sheetName, IEnumerable<NodeViewModel> nodes) =>
        exportService.ExportTemplate(filePath, sheetName, nodes);

    public string? SelectFile(string fileName) => dialogService.SelectFile(fileName);

    public Task SendAsync(string recipient, string subject, string attachmentPath) => emailService.SendAsync(recipient, subject, attachmentPath);

    public void ShowPreview(string title, IReadOnlyList<(string Header, double Width)> columns, IEnumerable<IReadOnlyList<string>> rows) =>
        dialogService.ShowPreview(title, columns, rows);

    public void ShowPreviewWithIcons(string title, IReadOnlyList<(string Header, double Width)> columns, IEnumerable<ReportPreviewRow> rows) =>
        dialogService.ShowPreviewWithIcons(title, columns, rows);

    public TemplateNodeEdit? Show(TemplateNodeModel? node, EnergyGate.Common.Enums.DocumentType documentType, IReadOnlyList<WorkspaceNodeModel> points, bool clearName = false) =>
        dialogService.Show(node, documentType, points, clearName);

    public void Show(EnergyGate.Core.BusinessLogic.Contracts.PointStateAuditReport report) => dialogService.Show(report);

    public Task RunAsync(string title, IReadOnlyList<string> stages, Func<ICalculationWorkflowSession, Task> workflow) =>
        dialogService.RunAsync(title, stages, workflow);

    public bool Confirm(string title, string message) => dialogService.Confirm(title, message);

    public void ShowInformation(string title, string message) => dialogService.ShowInformation(title, message);

    public void ShowWarning(string title, string message) => dialogService.ShowWarning(title, message);

    public bool? ShowDialog(IDialogViewModel viewModel) => dialogService.ShowDialog(viewModel);
}
