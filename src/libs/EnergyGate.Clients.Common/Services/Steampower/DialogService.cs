using CommunityToolkit.Mvvm.Messaging;
using CommunityToolkit.Mvvm.Messaging.Messages;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Abstractions.Interfaces.Steampower;
using EnergyGate.Clients.Common.Messages.Dialogs;
using EnergyGate.Clients.Common.Messages.Steampower;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Clients.Common.Models.Steampower;
using EnergyGate.Clients.Common.ViewModels.Dialogs;
using EnergyGate.Clients.Common.ViewModels.Steampower.Dialogs;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;

namespace EnergyGate.Clients.Common.Services.Steampower;

public class DialogService(IMessenger messenger, IClipboardService? clipboardService = null) : IDialogService
{
    public Task<string?> SelectFileAsync(string fileName) =>
        SendAsync<SelectReportFileRequest, string?>(new SelectReportFileRequest(fileName));

    public async Task ShowPreviewAsync(string title, IReadOnlyList<(string Header, double Width)> columns, IEnumerable<IReadOnlyList<string>> rows)
    {
        var request = new ShowReportPreviewRequest(title, columns, rows);
        _ = await SendAsync<ShowReportPreviewRequest, bool>(request);
    }

    public async Task ShowPreviewWithIconsAsync(string title, IReadOnlyList<(string Header, double Width)> columns, IEnumerable<ReportPreviewRow> rows)
    {
        var request = new ShowReportPreviewRequest(title, columns, rows);
        _ = await SendAsync<ShowReportPreviewRequest, bool>(request);
    }

    public Task ShowAsync(PointStateAuditReport report) =>
        ShowDialogAsync(new PointStateAuditViewModel(report, clipboardService));

    public async Task RunAsync(string title, IReadOnlyList<string> stages, SteampowerPeriodPrecheckResult precheck, Func<ICalculationWorkflowSession, Task> workflow) =>
        _ = await SendAsync<RunCalculationWorkflowRequest, bool>(new RunCalculationWorkflowRequest(title, stages, precheck, workflow));

    public Task<bool> ConfirmAsync(string title, string message) =>
        SendAsync<ConfirmDialogRequest, bool>(new ConfirmDialogRequest(title, message));

    public async Task ShowInformationAsync(string title, string message) =>
        _ = await SendAsync<InformationDialogRequest, bool>(new InformationDialogRequest(title, message));

    public async Task ShowWarningAsync(string title, string message) =>
        _ = await SendAsync<WarningDialogRequest, bool>(new WarningDialogRequest(title, message));

    public async Task<TemplateNodeEdit?> ShowAsync(TemplateNodeModel? node, DocumentType documentType, IReadOnlyList<WorkspaceNodeModel> points, bool clearName = false)
    {
        var pointOptions = points.Select(point => new TemplatePointOption(point.Id, point.Name, point.Address, point.Caption)).ToList();
        var viewModel = new TemplateNodeEditorViewModel(
            clearName ? string.Empty : node?.Name ?? string.Empty,
            node?.Type ?? ObjectType.Object,
            node?.Sign ?? string.Empty,
            node?.Koe,
            node?.Code1C ?? string.Empty,
            node?.TypeId ?? 0,
            node?.TypeIdT ?? 0,
            documentType,
            pointOptions);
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
