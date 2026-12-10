using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Abstractions.Interfaces.Steampower;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Clients.Common.Models.Steampower;
using EnergyGate.Clients.Common.ViewModels.Dialogs;
using EnergyGate.Clients.Common.ViewModels.Steampower.Dialogs;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
using Steampower.Avalonia;
using Steampower.Avalonia.ViewModels.Dialogs;
using Steampower.Avalonia.Views.Dialogs;

namespace Steampower.Avalonia.Services;

/// <summary>Реализует диалоги, выбор файлов, предпросмотр и печать для Avalonia.</summary>
public class AvaloniaDialogService(IClipboardService clipboardService) : IReportExportDialogService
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

    public async Task<ReportDestination?> SelectReportDestinationAsync(string title)
    {
        var options = new ReportExportOptionsViewModel { Title = title };
        if (await ShowViewModelAsync(options) != true) return null;

        var provider = options.SelectedProviderOption.Provider;

        var extension = provider.FileExtension();
        var fileType = provider == ReportProvider.Pdf
            ? new FilePickerFileType("Документ PDF") { Patterns = ["*.pdf"] }
            : new FilePickerFileType("Книга Excel") { Patterns = ["*.xlsx"] };
        var topLevel = TopLevel.GetTopLevel(Owner)
            ?? throw new InvalidOperationException("Провайдер хранения недоступен для главного окна.");
        var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = $"Сохранить отчёт: {title}",
            SuggestedFileName = $"{title}{extension}",
            DefaultExtension = extension.TrimStart('.'),
            FileTypeChoices = [fileType]
        });
        if (file is null) return null;

        var path = file.Path.LocalPath;
        if (!string.Equals(Path.GetExtension(path), extension, StringComparison.OrdinalIgnoreCase))
            path = Path.ChangeExtension(path, extension);
        return new ReportDestination(path, provider);
    }

    /// <summary>Показывает табличный или PDF-предпросмотр созданного отчета.</summary>
    public async Task ShowExportPreviewAsync(ReportLayout layout, ReportDocument document, ReportProvider provider, string outputPath)
    {
        var viewModel = new ReportPreviewViewModel(layout, document, provider, outputPath);
        await ShowViewModelAsync(viewModel);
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
