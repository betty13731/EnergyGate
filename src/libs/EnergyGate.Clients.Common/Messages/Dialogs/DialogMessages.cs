using CommunityToolkit.Mvvm.Messaging.Messages;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Models;

namespace EnergyGate.Clients.Common.Messages.Dialogs;

public class SelectReportFileRequest(string fileName) : RequestMessage<string?>
{
    public string FileName { get; } = fileName;
}

public class ShowReportPreviewRequest : RequestMessage<bool>
{
    public string Title { get; }
    public IReadOnlyList<(string Header, double Width)> Columns { get; }
    public IEnumerable<IReadOnlyList<string>>? Rows { get; }
    public IEnumerable<ReportPreviewRow>? IconRows { get; }

    public ShowReportPreviewRequest(string title, IReadOnlyList<(string Header, double Width)> columns, IEnumerable<IReadOnlyList<string>> rows)
    {
        Title = title;
        Columns = columns;
        Rows = rows;
    }

    public ShowReportPreviewRequest(string title, IReadOnlyList<(string Header, double Width)> columns, IEnumerable<ReportPreviewRow> rows)
    {
        Title = title;
        Columns = columns;
        IconRows = rows;
    }
}

public class RunCalculationWorkflowRequest(
    string title,
    IReadOnlyList<string> stages,
    Func<ICalculationWorkflowSession, Task> workflow) : AsyncRequestMessage<bool>
{
    public string Title { get; } = title;
    public IReadOnlyList<string> Stages { get; } = stages;
    public Func<ICalculationWorkflowSession, Task> Workflow { get; } = workflow;
}

public class ConfirmDialogRequest(string title, string message) : RequestMessage<bool>
{
    public string Title { get; } = title;
    public string Message { get; } = message;
}

public class InformationDialogRequest(string title, string message) : RequestMessage<bool>
{
    public string Title { get; } = title;
    public string Message { get; } = message;
}

public class WarningDialogRequest(string title, string message) : RequestMessage<bool>
{
    public string Title { get; } = title;
    public string Message { get; } = message;
}

public class ShowCustomDialogRequest(IDialogViewModel viewModel) : RequestMessage<bool?>
{
    public IDialogViewModel ViewModel { get; } = viewModel;
}
