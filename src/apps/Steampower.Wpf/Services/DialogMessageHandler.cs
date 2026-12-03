using System.Windows;
using CommunityToolkit.Mvvm.Messaging;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Abstractions.Interfaces.Steampower;
using EnergyGate.Clients.Common.Messages.Dialogs;
using EnergyGate.Clients.Common.Messages.Steampower;
using Steampower.Wpf.Views.Dialogs;

namespace Steampower.Wpf.Services;

/// <summary>Регистрирует обработчики UI-запросов Messenger и направляет WPF-операции в Dispatcher.</summary>
public class DialogMessageHandler
{
    public DialogMessageHandler(
        IMessenger messenger,
        ExcelSaveDialogService fileDialogService,
        CalculationWorkflowDialogService workflowDialogService,
        IDialogService dialogService)
    {
        messenger.Register<SelectReportFileRequest>(this, (_, request) =>
            request.Reply(InvokeOnUiAsync(() => fileDialogService.SelectFileAsync(request.FileName))));

        messenger.Register<ShowReportPreviewRequest>(this, (_, request) =>
            request.Reply(ShowReportPreviewAsync(request, dialogService)));

        messenger.Register<RunCalculationWorkflowRequest>(this, (_, request) =>
            request.Reply(InvokeOnUiAsync(() => RunCalculationWorkflowAsync(workflowDialogService, request))));

        messenger.Register<ConfirmDialogRequest>(this, (_, request) =>
            request.Reply(InvokeOnUiAsync(() => workflowDialogService.ConfirmAsync(request.Title, request.Message))));

        messenger.Register<InformationDialogRequest>(this, (_, request) =>
            request.Reply(InvokeOnUiAsync(async () =>
            {
                await workflowDialogService.ShowInformationAsync(request.Title, request.Message);
                return true;
            })));

        messenger.Register<WarningDialogRequest>(this, (_, request) =>
            request.Reply(InvokeOnUiAsync(async () =>
            {
                await workflowDialogService.ShowWarningAsync(request.Title, request.Message);
                return true;
            })));

        messenger.Register<ShowCustomDialogRequest>(this, (_, request) =>
            request.Reply(InvokeOnUiAsync(() => new CommonDialogWindow(request.ViewModel).ShowAsync())));
    }

    private static Task<T> InvokeOnUiAsync<T>(Func<Task<T>> function)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
            return function();

        return dispatcher.InvokeAsync(function).Task.Unwrap();
    }

    private static async Task<bool> RunCalculationWorkflowAsync(
        ICalculationWorkflowDialogService workflowDialogService,
        RunCalculationWorkflowRequest request)
    {
        await workflowDialogService.RunAsync(request.Title, request.Stages, request.Precheck, request.Workflow);
        return true;
    }

    private static async Task<bool> ShowReportPreviewAsync(ShowReportPreviewRequest request, IDialogService dialogService)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
            return await ShowPreviewOnUiAsync(request, dialogService);

        // Формирование постраничного WPF-документа создаёт UI-объекты и должно стартовать на UI-потоке.
        return await dispatcher.InvokeAsync(() => ShowPreviewOnUiAsync(request, dialogService)).Task.Unwrap();
    }

    private static async Task<bool> ShowPreviewOnUiAsync(ShowReportPreviewRequest request, IDialogService dialogService)
    {
        if (request.IconRows is not null)
        {
            await TreeReportPrintService.ShowPreviewWithIconsAsync(
                request.Title,
                request.Columns,
                request.IconRows,
                dialogService,
                message => dialogService.ShowWarningAsync("Печать отчёта", message));
            return true;
        }

        if (request.Rows is not null)
        {
            await TreeReportPrintService.ShowPreviewAsync(
                request.Title,
                request.Columns,
                request.Rows,
                dialogService,
                message => dialogService.ShowWarningAsync("Печать отчёта", message));
            return true;
        }

        return false;
    }
}
