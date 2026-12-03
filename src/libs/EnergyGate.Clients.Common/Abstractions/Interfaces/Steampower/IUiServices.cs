using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Clients.Common.Models.Steampower;
using EnergyGate.Clients.Common.ViewModels.Steampower;
using EnergyGate.Clients.Common.ViewModels.Steampower.Dialogs;
using EnergyGate.Common.Enums;
using EnergyGate.Clients.Common.Abstractions.Interfaces;

namespace EnergyGate.Clients.Common.Abstractions.Interfaces.Steampower;

/// <summary>Экспортирует клиентские отчеты, точки и шаблоны в табличный формат.</summary>
public interface IReportExportService
{
    void ExportReport(string filePath, string sheetName, IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string>> rows);
    void ExportReport(string filePath, string sheetName, IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string>> rows, IEnumerable<ReportPreviewRow> previewRows);
    void ExportPoints(string filePath, IEnumerable<WorkspaceNodeViewModel> points, IEnumerable<DailyMeasurementViewModel> dailyRows);
    void ExportTemplate(string filePath, string sheetName, IEnumerable<NodeViewModel> nodes);
}

/// <summary>Открывает предпросмотр обычных или иерархических отчетных строк.</summary>
public interface IReportPreviewService
{
    Task ShowPreviewAsync(string title, IReadOnlyList<(string Header, double Width)> columns, IEnumerable<IReadOnlyList<string>> rows);
    Task ShowPreviewWithIconsAsync(string title, IReadOnlyList<(string Header, double Width)> columns, IEnumerable<ReportPreviewRow> rows);
}

/// <summary>Показывает пользователю результат аудита состояния точек.</summary>
public interface IPointStateAuditDialogService
{
    Task ShowAsync(PointStateAuditReport report);
}

/// <summary>Проводит диалоговый workflow этапов расчета, подтверждений и сообщений.</summary>
public interface ICalculationWorkflowDialogService
{
    Task RunAsync(string title, IReadOnlyList<string> stages, SteampowerPeriodPrecheckResult precheck, Func<ICalculationWorkflowSession, Task> workflow);
    Task<bool> ConfirmAsync(string title, string message);
    Task ShowInformationAsync(string title, string message);
    Task ShowWarningAsync(string title, string message);
}

/// <summary>Передает бизнес-сценарию выборы, подтверждения и ход расчета из UI.</summary>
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

/// <summary>Открывает редактор узла шаблона и возвращает подтвержденные изменения.</summary>
public interface ITemplateNodeEditorService
{
    Task<TemplateNodeEdit?> ShowAsync(TemplateNodeModel? node, DocumentType documentType, IReadOnlyList<WorkspaceNodeModel> points, bool clearName = false);
}

/// <summary>Объединяет UI-контракты экспорта отчета, PDF и диалогов Steampower.</summary>
public interface IUiServices : IReportExportService, IReportPdfExportService, IDialogService
{
}
