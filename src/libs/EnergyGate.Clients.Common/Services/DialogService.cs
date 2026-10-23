using CommunityToolkit.Mvvm.Messaging;
using CommunityToolkit.Mvvm.Messaging.Messages;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Messages.Dialogs;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Clients.Common.ViewModels.Steampower;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;

namespace EnergyGate.Clients.Common.Services;

public class DialogService(IMessenger messenger, IClipboardService? clipboardService = null) : IDialogService
{
    public string? SelectFile(string fileName) => Send<SelectReportFileRequest, string?>(new SelectReportFileRequest(fileName));

    public void ShowPreview(string title, IReadOnlyList<(string Header, double Width)> columns, IEnumerable<IReadOnlyList<string>> rows) =>
        Send<ShowReportPreviewRequest, bool>(new ShowReportPreviewRequest(title, columns, rows));

    public void ShowPreviewWithIcons(string title, IReadOnlyList<(string Header, double Width)> columns, IEnumerable<ReportPreviewRow> rows) =>
        Send<ShowReportPreviewRequest, bool>(new ShowReportPreviewRequest(title, columns, rows));

    public void Show(PointStateAuditReport report) =>
        ShowDialog(new PointStateAuditViewModel(report, clipboardService));

    public async Task RunAsync(string title, IReadOnlyList<string> stages, Func<ICalculationWorkflowSession, Task> workflow)
    {
        var request = new RunCalculationWorkflowRequest(title, stages, workflow);
        _ = messenger.Send(request);
        if (request.HasReceivedResponse)
        {
            await request;
        }
    }

    public bool Confirm(string title, string message) =>
        Send<ConfirmDialogRequest, bool>(new ConfirmDialogRequest(title, message));

    public void ShowInformation(string title, string message) =>
        Send<InformationDialogRequest, bool>(new InformationDialogRequest(title, message));

    public void ShowWarning(string title, string message) =>
        Send<WarningDialogRequest, bool>(new WarningDialogRequest(title, message));

    public TemplateNodeEdit? Show(TemplateNodeModel? node, DocumentType documentType, IReadOnlyList<WorkspaceNodeModel> points, bool clearName = false)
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
        return ShowDialog(viewModel) == true ? viewModel.Edit : null;
    }

    public bool? ShowDialog(IDialogViewModel viewModel) =>
        Send<ShowCustomDialogRequest, bool?>(new ShowCustomDialogRequest(viewModel));

    private TResponse? Send<TRequest, TResponse>(TRequest request)
        where TRequest : RequestMessage<TResponse>
    {
        messenger.Send(request);
        return request.HasReceivedResponse ? request.Response : default;
    }
}
