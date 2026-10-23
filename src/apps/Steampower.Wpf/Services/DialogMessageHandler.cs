using System.Windows;
using CommunityToolkit.Mvvm.Messaging;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Messages.Dialogs;
using Steampower.Wpf.Views;

namespace Steampower.Wpf.Services;

public class DialogMessageHandler
{
    public DialogMessageHandler(
        IMessenger messenger,
        ExcelSaveDialogService fileDialogService,
        CalculationWorkflowDialogService workflowDialogService,
        IDialogService dialogService)
    {
        messenger.Register<SelectReportFileRequest>(this, (_, request) =>
            request.Reply(InvokeOnUi(() => fileDialogService.SelectFile(request.FileName))));

        messenger.Register<ShowReportPreviewRequest>(this, (_, request) =>
        {
            var shown = InvokeOnUi(() =>
            {
                if (request.IconRows is not null)
                {
                    TreeReportPrintService.ShowPreviewWithIcons(
                        request.Title,
                        request.Columns,
                        request.IconRows,
                        message => dialogService.ShowWarning("Печать отчёта", message));
                    return true;
                }

                if (request.Rows is not null)
                {
                    TreeReportPrintService.ShowPreview(
                        request.Title,
                        request.Columns,
                        request.Rows,
                        message => dialogService.ShowWarning("Печать отчёта", message));
                    return true;
                }

                return false;
            });

            request.Reply(shown);
        });

        messenger.Register<RunCalculationWorkflowRequest>(this, (_, request) =>
            request.Reply(RunCalculationWorkflowAsync(workflowDialogService, request)));

        messenger.Register<ConfirmDialogRequest>(this, (_, request) =>
            request.Reply(InvokeOnUi(() => workflowDialogService.Confirm(request.Title, request.Message))));

        messenger.Register<InformationDialogRequest>(this, (_, request) =>
        {
            InvokeOnUi(() => workflowDialogService.ShowInformation(request.Title, request.Message));
            request.Reply(true);
        });

        messenger.Register<WarningDialogRequest>(this, (_, request) =>
        {
            InvokeOnUi(() => workflowDialogService.ShowWarning(request.Title, request.Message));
            request.Reply(true);
        });

        messenger.Register<ShowCustomDialogRequest>(this, (_, request) =>
            request.Reply(InvokeOnUi(() => new CommonDialogWindow(request.ViewModel).ShowDialog())));
    }

    private static void InvokeOnUi(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            action();
        }
        else
        {
            dispatcher.Invoke(action);
        }
    }

    private static T InvokeOnUi<T>(Func<T> function)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            return function();
        }

        return dispatcher.Invoke(function);
    }

    private static async Task<bool> RunCalculationWorkflowAsync(
        ICalculationWorkflowDialogService workflowDialogService,
        RunCalculationWorkflowRequest request)
    {
        await workflowDialogService.RunAsync(request.Title, request.Stages, request.Workflow);
        return true;
    }
}
