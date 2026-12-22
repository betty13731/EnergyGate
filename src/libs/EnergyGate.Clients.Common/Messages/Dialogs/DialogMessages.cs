using CommunityToolkit.Mvvm.Messaging.Messages;
using EnergyGate.Clients.Common.Abstractions.Interfaces;

namespace EnergyGate.Clients.Common.Messages.Dialogs;

public class SelectReportFileRequest(string fileName) : AsyncRequestMessage<string?>
{
    public string FileName { get; } = fileName;
}

public class ConfirmDialogRequest(string title, string message) : AsyncRequestMessage<bool>
{
    public string Title { get; } = title;
    public string Message { get; } = message;
}

public class InformationDialogRequest(string title, string message) : AsyncRequestMessage<bool>
{
    public string Title { get; } = title;
    public string Message { get; } = message;
}

public class WarningDialogRequest(string title, string message) : AsyncRequestMessage<bool>
{
    public string Title { get; } = title;
    public string Message { get; } = message;
}

public class ShowCustomDialogRequest(IDialogViewModel viewModel) : AsyncRequestMessage<bool?>
{
    public IDialogViewModel ViewModel { get; } = viewModel;
}
