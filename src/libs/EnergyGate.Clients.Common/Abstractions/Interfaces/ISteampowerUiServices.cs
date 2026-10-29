using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Clients.Common.ViewModels.Dialogs;
using EnergyGate.Clients.Common.ViewModels.Steampower;
using EnergyGate.Common.Enums;

namespace EnergyGate.Clients.Common.Abstractions.Interfaces;

public interface ISteampowerReportExportService
{
    void ExportReport(string filePath, string sheetName, IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string>> rows);
    void ExportPoints(string filePath, IEnumerable<WorkspaceNodeViewModel> points, IEnumerable<DailyMeasurementViewModel> dailyRows);
    void ExportTemplate(string filePath, string sheetName, IEnumerable<NodeViewModel> nodes);
}

public interface IReportPdfExportService
{
    void ExportReport(string filePath, string title, IReadOnlyList<(string Header, double Width)> columns, IEnumerable<IReadOnlyList<string>> rows);
}

public interface IReportFileDialogService
{
    Task<string?> SelectFileAsync(string fileName);
}

/* Email sending is temporarily disabled.
public interface IReportEmailService
{
    Task SendAsync(string recipient, string subject, string attachmentPath);
}
*/

public interface ISteampowerReportPreviewService
{
    Task ShowPreviewAsync(string title, IReadOnlyList<(string Header, double Width)> columns, IEnumerable<IReadOnlyList<string>> rows);
    Task ShowPreviewWithIconsAsync(string title, IReadOnlyList<(string Header, double Width)> columns, IEnumerable<ReportPreviewRow> rows);
}

public interface IPointStateAuditDialogService
{
    Task ShowAsync(PointStateAuditReport report);
}

public interface ICalculationWorkflowDialogService
{
    Task RunAsync(string title, IReadOnlyList<string> stages, SteampowerPeriodPrecheckResult precheck, Func<ICalculationWorkflowSession, Task> workflow);
    Task<bool> ConfirmAsync(string title, string message);
    Task ShowInformationAsync(string title, string message);
    Task ShowWarningAsync(string title, string message);
}

public interface ICalculationWorkflowSession
{
    bool DeleteArchiveAndCache { get; }
    CalculationStructureChoice StructureChoice { get; }
    void StartStage(string name);
    void CompleteStage(string details);
    void FailStage(string details);
    void AddMessage(string message);
    Task<bool> ConfirmAsync(string title, string message);
    void Stop(string message);
    void Complete(string message);
}

public interface ITemplateNodeEditorService
{
    Task<TemplateNodeEdit?> ShowAsync(TemplateNodeModel? node, DocumentType documentType, IReadOnlyList<WorkspaceNodeModel> points, bool clearName = false);
}

public interface ISteampowerUiServices : ISteampowerReportExportService, IReportPdfExportService, IDialogService
{
}
