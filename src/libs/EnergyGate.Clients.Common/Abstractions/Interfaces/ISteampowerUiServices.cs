using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Clients.Common.ViewModels.Steampower;
using EnergyGate.Common.Enums;

namespace EnergyGate.Clients.Common.Abstractions.Interfaces;

public interface ISteampowerReportExportService
{
    void ExportReport(string filePath, string sheetName, IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string>> rows);
    void ExportPoints(string filePath, IEnumerable<WorkspaceNodeViewModel> points, IEnumerable<DailyMeasurementViewModel> dailyRows);
    void ExportTemplate(string filePath, string sheetName, IEnumerable<NodeViewModel> nodes);
}

public interface IReportFileDialogService
{
    string? SelectFile(string fileName);
}

public interface IReportEmailService
{
    Task SendAsync(string recipient, string subject, string attachmentPath);
}

public interface ISteampowerReportPreviewService
{
    void ShowPreview(string title, IReadOnlyList<(string Header, double Width)> columns, IEnumerable<IReadOnlyList<string>> rows);
    void ShowPreviewWithIcons(string title, IReadOnlyList<(string Header, double Width)> columns, IEnumerable<ReportPreviewRow> rows);
}

public interface IPointStateAuditDialogService
{
    void Show(PointStateAuditReport report);
}

public interface ICalculationWorkflowDialogService
{
    Task RunAsync(string title, IReadOnlyList<string> stages, Func<ICalculationWorkflowSession, Task> workflow);
    bool Confirm(string title, string message);
    void ShowInformation(string title, string message);
    void ShowWarning(string title, string message);
}

public interface ICalculationWorkflowSession
{
    bool DeleteArchiveAndCache { get; }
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
    TemplateNodeEdit? Show(TemplateNodeModel? node, DocumentType documentType, IReadOnlyList<WorkspaceNodeModel> points, bool clearName = false);
}

public interface ISteampowerUiServices : ISteampowerReportExportService, IReportEmailService, IDialogService
{
}
