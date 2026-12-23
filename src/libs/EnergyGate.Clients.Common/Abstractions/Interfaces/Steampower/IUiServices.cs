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

/// <summary>Показывает выбор структуры, ход расчёта и общие сообщения.</summary>
public interface ICalculationWorkflowDialogService
{
    Task RunAsync(string title, IReadOnlyList<string> stages, SteampowerPeriodPrecheckResult precheck, bool publish, Func<ICalculationWorkflowSession, Task> workflow);
    Task<bool> ConfirmAsync(string title, string message);
    Task ShowInformationAsync(string title, string message);
    Task ShowWarningAsync(string title, string message);
}

/// <summary>Передаёт выбор структуры, отмену и ход расчёта.</summary>
public interface ICalculationWorkflowSession
{
    CalculationStructureChoice StructureChoice { get; }
    CancellationToken CancellationToken { get; }
    void StartStage(string name);
    void CompleteStage(string details);
    void FailStage(string details);
    void Stop(string message);
    void Complete();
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
