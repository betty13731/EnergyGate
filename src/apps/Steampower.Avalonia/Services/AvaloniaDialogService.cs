using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using System.Diagnostics;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Clients.Common.Services;
using EnergyGate.Clients.Common.ViewModels.Dialogs;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
using Steampower.Avalonia;
using Steampower.Avalonia.ViewModels.Dialogs;
using Steampower.Avalonia.Views.Dialogs;

namespace Steampower.Avalonia.Services;

public class AvaloniaDialogService(IClipboardService clipboardService, IReportPdfExportService pdfExportService)
{
    private static Window Owner => App.MainWindow ?? throw new InvalidOperationException("Главное окно ещё не создано.");

    public async Task<string?> SelectFileAsync(string fileName)
    {
        var topLevel = TopLevel.GetTopLevel(Owner)
            ?? throw new InvalidOperationException("Провайдер хранения недоступен для главного окна.");
        var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = $"Экспорт: {fileName}",
            SuggestedFileName = $"{fileName}.xlsx",
            DefaultExtension = "xlsx",
            FileTypeChoices = [new FilePickerFileType("Книга Excel") { Patterns = ["*.xlsx"] }]
        });
        return file?.Path.LocalPath;
    }

    public Task ShowPreviewAsync(string title, IReadOnlyList<(string Header, double Width)> columns, IEnumerable<IReadOnlyList<string>> rows) =>
        ShowPreviewCoreAsync(title, columns, rows.Select(row => new ReportPreviewItem(row.ToArray())).ToArray());

    public Task ShowPreviewWithIconsAsync(string title, IReadOnlyList<(string Header, double Width)> columns, IEnumerable<ReportPreviewRow> rows)
    {
        return ShowPreviewCoreAsync(title, columns, rows.Select(row => new ReportPreviewItem(row.Values, row)).ToArray());
    }

    private async Task ShowPreviewCoreAsync(string title, IReadOnlyList<(string Header, double Width)> columns, IReadOnlyList<ReportPreviewItem> rows)
    {
        var viewModel = new ReportPreviewViewModel(title, columns, rows, SavePreviewPdfAsync, PrintPreviewAsync);
        await new ReportPreviewWindow(viewModel).ShowDialog<bool?>(Owner);
    }

    private async Task PrintPreviewAsync(ReportPreviewViewModel viewModel)
    {
        try
        {
            var rows = viewModel.Rows.Select(row => row.ToPdfValues()).ToArray();
            if (OperatingSystem.IsWindows())
            {
                var printed = await AvaloniaWindowsPrintService.PrintAsync(viewModel.Title, viewModel.Columns, rows);
                if (printed)
                    viewModel.Status = "Документ отправлен на печать.";
                return;
            }

            if (OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
            {
                await PrintWithCupsAsync(viewModel.Title, viewModel.Columns, rows);
                viewModel.Status = "Документ отправлен на печать.";
                return;
            }

            viewModel.Status = "Печать на этой платформе не поддерживается.";
        }
        catch (Exception exception)
        {
            viewModel.Status = $"Ошибка печати: {exception.Message}";
        }
    }

    private async Task PrintWithCupsAsync(
        string title,
        IReadOnlyList<(string Header, double Width)> columns,
        IReadOnlyList<string[]> rows)
    {
        var pdfPath = Path.Combine(Path.GetTempPath(), $"EnergyGate-{Guid.NewGuid():N}.pdf");
        try
        {
            await Task.Run(() => pdfExportService.ExportReport(pdfPath, title, columns, rows));

            var startInfo = new ProcessStartInfo("lp")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true
            };
            startInfo.ArgumentList.Add(pdfPath);

            using var process = Process.Start(startInfo)
                ?? throw new InvalidOperationException("Не удалось запустить CUPS lp.");
            var errorTask = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();
            var error = await errorTask;

            if (process.ExitCode != 0)
                throw new InvalidOperationException($"lp завершился с кодом {process.ExitCode}: {error.Trim()}");
        }
        finally
        {
            if (File.Exists(pdfPath))
                File.Delete(pdfPath);
        }
    }

    private async Task SavePreviewPdfAsync(ReportPreviewViewModel viewModel)
    {
        try
        {
            var topLevel = TopLevel.GetTopLevel(Owner)
                ?? throw new InvalidOperationException("Провайдер хранения недоступен для главного окна.");
            var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = $"Сохранить отчёт: {viewModel.Title}",
                SuggestedFileName = $"{viewModel.Title}.pdf",
                DefaultExtension = "pdf",
                FileTypeChoices = [new FilePickerFileType("Документ PDF") { Patterns = ["*.pdf"] }]
            });
            if (file is null) return;
            await Task.Run(() => pdfExportService.ExportReport(
                file.Path.LocalPath,
                viewModel.Title,
                viewModel.Columns,
                viewModel.Rows.Select(row => row.ToPdfValues()).ToArray()));
            viewModel.Status = $"PDF сохранён: {file.Path.LocalPath}";
        }
        catch (Exception exception)
        {
            viewModel.Status = $"Ошибка сохранения PDF: {exception.Message}";
        }
    }

    public async Task<TemplateNodeEdit?> ShowAsync(TemplateNodeModel? node, DocumentType documentType, IReadOnlyList<WorkspaceNodeModel> points, bool clearName = false)
    {
        var editor = new TemplateNodeEditorViewModel(
            clearName ? string.Empty : node?.Name ?? string.Empty,
            node?.Type ?? ObjectType.Object,
            node?.Sign ?? string.Empty,
            node?.Koe,
            node?.Code1C ?? string.Empty,
            node?.TypeId ?? 0,
            node?.TypeIdT ?? 0,
            documentType,
            points.Select(point => new TemplatePointOption(point.Id, point.Name, point.Address, point.Caption)).ToList());
        return await ShowViewModelAsync(editor) == true ? editor.Edit : null;
    }

    public async Task ShowAsync(PointStateAuditReport report)
    {
        var audit = new PointStateAuditViewModel(report, clipboardService);
        await ShowViewModelAsync(audit);
    }

    public async Task RunAsync(string title, IReadOnlyList<string> stages, SteampowerPeriodPrecheckResult precheck, Func<ICalculationWorkflowSession, Task> workflow)
    {
        var synchronizationContext = new AvaloniaUiSynchronizationContext();
        var viewModel = new CalculationWorkflowViewModel(title, stages, precheck, workflow, synchronizationContext);
        var window = new Views.Dialogs.CommonDialogWindow(viewModel);
        var dialogTask = window.ShowDialog<bool?>(Owner);
        try
        {
            await viewModel.WorkflowCompletion;
        }
        finally
        {
            if (window.IsVisible) window.Close();
            await dialogTask;
        }
    }

    public async Task<bool> ConfirmAsync(string title, string message) =>
        await ShowViewModelAsync(new MessageDialogViewModel(title, message, isConfirmation: true)) == true;

    public Task ShowInformationAsync(string title, string message) =>
        ShowViewModelAsync(new MessageDialogViewModel(title, message));

    public Task ShowWarningAsync(string title, string message) =>
        ShowViewModelAsync(new MessageDialogViewModel(title, message, isWarning: true));

    public Task<bool?> ShowDialogAsync(IDialogViewModel viewModel) => ShowViewModelAsync(viewModel);

    private static Task<bool?> ShowViewModelAsync(IDialogViewModel viewModel) =>
        new Views.Dialogs.CommonDialogWindow(viewModel).ShowDialog<bool?>(Owner);

    private sealed class AvaloniaUiSynchronizationContext : SynchronizationContext
    {
        public override void Post(SendOrPostCallback callback, object? state) => Dispatcher.UIThread.Post(() => callback(state));

        public override void Send(SendOrPostCallback callback, object? state) =>
            Dispatcher.UIThread.Invoke(() => callback(state));
    }
}
