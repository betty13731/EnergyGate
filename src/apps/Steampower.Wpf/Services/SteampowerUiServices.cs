using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Abstractions.Interfaces.Steampower;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Clients.Common.Models.Steampower;
using EnergyGate.Clients.Common.ViewModels.Steampower;
using EnergyGate.Clients.Common.ViewModels.Steampower.Dialogs;
using EnergyGate.Core.BusinessLogic.Contracts;

namespace Steampower.Wpf.Services;

/// <summary>Связывает общие экспортные и диалоговые контракты с реализациями WPF.</summary>
public class SteampowerUiServices(
    IReportExportService exportService,
    IReportPdfExportService pdfExportService,
    IDialogService dialogService) : IUiServices
{
    public void ExportReport(string filePath, string sheetName, IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string>> rows) =>
        exportService.ExportReport(filePath, sheetName, headers, rows);

    public void ExportReport(string filePath, string sheetName, IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string>> rows, IEnumerable<ReportPreviewRow> previewRows) =>
        exportService.ExportReport(filePath, sheetName, headers, rows, previewRows);

    public void ExportPoints(string filePath, IEnumerable<WorkspaceNodeViewModel> points, IEnumerable<DailyMeasurementViewModel> dailyRows) =>
        exportService.ExportPoints(filePath, points, dailyRows);

    public void ExportTemplate(string filePath, string sheetName, IEnumerable<NodeViewModel> nodes) =>
        exportService.ExportTemplate(filePath, sheetName, nodes);

    public void ExportReport(string filePath, string title, IReadOnlyList<(string Header, double Width)> columns, IEnumerable<IReadOnlyList<string>> rows) =>
        pdfExportService.ExportReport(filePath, title, columns, rows);

    public Task<string?> SelectFileAsync(string fileName) => dialogService.SelectFileAsync(fileName);


    public Task ShowPreviewAsync(string title, IReadOnlyList<(string Header, double Width)> columns, IEnumerable<IReadOnlyList<string>> rows) =>
        dialogService.ShowPreviewAsync(title, columns, rows);

    public Task ShowPreviewWithIconsAsync(string title, IReadOnlyList<(string Header, double Width)> columns, IEnumerable<ReportPreviewRow> rows) =>
        dialogService.ShowPreviewWithIconsAsync(title, columns, rows);

    public Task<TemplateNodeEdit?> ShowAsync(TemplateNodeModel? node, EnergyGate.Common.Enums.DocumentType documentType, IReadOnlyList<WorkspaceNodeModel> points, bool clearName = false) =>
        dialogService.ShowAsync(node, documentType, points, clearName);

    public Task ShowAsync(EnergyGate.Core.BusinessLogic.Contracts.PointStateAuditReport report) => dialogService.ShowAsync(report);

    public Task RunAsync(string title, IReadOnlyList<string> stages, SteampowerPeriodPrecheckResult precheck, Func<ICalculationWorkflowSession, Task> workflow) =>
        dialogService.RunAsync(title, stages, precheck, workflow);

    public Task<bool> ConfirmAsync(string title, string message) => dialogService.ConfirmAsync(title, message);

    public Task ShowInformationAsync(string title, string message) => dialogService.ShowInformationAsync(title, message);

    public Task ShowWarningAsync(string title, string message) => dialogService.ShowWarningAsync(title, message);

    public Task<bool?> ShowDialogAsync(IDialogViewModel viewModel) => dialogService.ShowDialogAsync(viewModel);
}
