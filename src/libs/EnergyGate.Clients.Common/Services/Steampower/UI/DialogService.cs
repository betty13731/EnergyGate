using CommunityToolkit.Mvvm.Messaging;
using CommunityToolkit.Mvvm.Messaging.Messages;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Abstractions.Interfaces.Steampower;
using EnergyGate.Clients.Common.Messages.Dialogs;
using EnergyGate.Clients.Common.Messages.Steampower;
using EnergyGate.Clients.Common.Models.Steampower;
using EnergyGate.Clients.Common.ViewModels.Dialogs;
using EnergyGate.Clients.Common.ViewModels.Steampower.Dialogs;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;

namespace EnergyGate.Clients.Common.Services.Steampower;

public class DialogService(IMessenger messenger) : IDialogService
{
    public Task<string?> SelectFileAsync(string fileName) =>
        SendAsync<SelectReportFileRequest, string?>(new SelectReportFileRequest(fileName));

    public async Task RunAsync(string title, IReadOnlyList<string> stages, SteampowerPeriodPrecheckResult precheck, bool publish, Func<ICalculationWorkflowSession, Task> workflow) =>
        _ = await SendAsync<RunCalculationWorkflowRequest, bool>(new RunCalculationWorkflowRequest(title, stages, precheck, publish, workflow));

    public Task<bool> ConfirmAsync(string title, string message) =>
        SendAsync<ConfirmDialogRequest, bool>(new ConfirmDialogRequest(title, message));

    public async Task ShowInformationAsync(string title, string message) =>
        _ = await SendAsync<InformationDialogRequest, bool>(new InformationDialogRequest(title, message));

    public async Task ShowWarningAsync(string title, string message) =>
        _ = await SendAsync<WarningDialogRequest, bool>(new WarningDialogRequest(title, message));

    public async Task<TemplateNodeEdit?> ShowAsync(TemplateNodeModel? node, DocumentType documentType, IReadOnlyList<WorkspaceNodeModel> points, bool clearName = false)
    {
        var viewModel = new TemplateNodeEditorViewModel(node, documentType, points, clearName);
        return await ShowDialogAsync(viewModel) == true ? viewModel.Edit : null;
    }

    public Task<bool?> ShowDialogAsync(IDialogViewModel viewModel) =>
        SendAsync<ShowCustomDialogRequest, bool?>(new ShowCustomDialogRequest(viewModel));

    private async Task<TResponse> SendAsync<TRequest, TResponse>(TRequest request)
        where TRequest : AsyncRequestMessage<TResponse>
    {
        messenger.Send(request);
        if (!request.HasReceivedResponse)
            throw new InvalidOperationException($"Обработчик диалога {typeof(TRequest).Name} не зарегистрирован.");
        return await request;
    }

}
