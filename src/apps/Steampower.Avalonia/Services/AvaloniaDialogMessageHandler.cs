using Avalonia.Threading;
using CommunityToolkit.Mvvm.Messaging;
using EnergyGate.Clients.Common.Messages.Dialogs;
using EnergyGate.Clients.Common.Messages.Steampower;

namespace Steampower.Avalonia.Services;

public class AvaloniaDialogMessageHandler
{
    public AvaloniaDialogMessageHandler(IMessenger messenger, AvaloniaDialogService dialogService)
    {
        messenger.Register<SelectReportFileRequest>(this, (_, request) =>
            request.Reply(InvokeOnUiAsync(() => dialogService.SelectFileAsync(request.FileName))));

        messenger.Register<RunCalculationWorkflowRequest>(this, (_, request) =>
            request.Reply(InvokeOnUiAsync(() => RunAsync(dialogService, request))));

        messenger.Register<ConfirmDialogRequest>(this, (_, request) =>
            request.Reply(InvokeOnUiAsync(() => dialogService.ConfirmAsync(request.Title, request.Message))));

        messenger.Register<InformationDialogRequest>(this, (_, request) =>
            request.Reply(InvokeOnUiAsync(() => ShowInformationAsync(dialogService, request))));

        messenger.Register<WarningDialogRequest>(this, (_, request) =>
            request.Reply(InvokeOnUiAsync(() => ShowWarningAsync(dialogService, request))));

        messenger.Register<ShowCustomDialogRequest>(this, (_, request) =>
            request.Reply(InvokeOnUiAsync(() => dialogService.ShowDialogAsync(request.ViewModel))));
    }

    private static async Task<bool> RunAsync(AvaloniaDialogService dialogService, RunCalculationWorkflowRequest request)
    {
        await dialogService.RunAsync(request.Title, request.Stages, request.Precheck, request.Publish, request.Workflow);
        return true;
    }

    private static async Task<bool> ShowInformationAsync(AvaloniaDialogService dialogService, InformationDialogRequest request)
    {
        await dialogService.ShowInformationAsync(request.Title, request.Message);
        return true;
    }

    private static async Task<bool> ShowWarningAsync(AvaloniaDialogService dialogService, WarningDialogRequest request)
    {
        await dialogService.ShowWarningAsync(request.Title, request.Message);
        return true;
    }

    private static Task<T> InvokeOnUiAsync<T>(Func<Task<T>> function) =>
        Dispatcher.UIThread.CheckAccess() ? function() : InvokeOnUiDispatcherAsync(function);

    private static async Task<T> InvokeOnUiDispatcherAsync<T>(Func<Task<T>> function)
    {
        return await Dispatcher.UIThread.InvokeAsync(function);
    }
}
