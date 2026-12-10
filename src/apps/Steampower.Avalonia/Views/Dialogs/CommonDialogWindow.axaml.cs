using Avalonia.Controls;
using Avalonia.Threading;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.ViewModels.Steampower.Dialogs;

namespace Steampower.Avalonia.Views.Dialogs;

public partial class CommonDialogWindow : Window
{
    private bool cancellationRequested;

    public CommonDialogWindow(IDialogViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        if (viewModel.CanResize)
        {
            CanResize = true;
        }
        else
        {
            CanResize = false;
        }
        if (!double.IsNaN(viewModel.WindowWidth)) Width = viewModel.WindowWidth;
        if (!double.IsNaN(viewModel.WindowHeight)) Height = viewModel.WindowHeight;
        if (viewModel.MinWindowWidth > 0) MinWidth = viewModel.MinWindowWidth;
        if (viewModel.MinWindowHeight > 0) MinHeight = viewModel.MinWindowHeight;
        SizeToContent = viewModel.CanResize || !double.IsNaN(viewModel.WindowHeight)
            ? SizeToContent.Manual
            : !double.IsNaN(viewModel.WindowWidth)
                ? SizeToContent.Height
                : SizeToContent.WidthAndHeight;

        viewModel.CloseRequested += OnCloseRequested;
        Closed += (_, _) => viewModel.CloseRequested -= OnCloseRequested;
        Closing += OnClosing;
    }

    private void OnCloseRequested(bool? result) => Dispatcher.UIThread.Post(() => Close(result));

    private void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (DataContext is not IDialogViewModel viewModel) return;
        if (!viewModel.CanClose)
        {
            e.Cancel = true;
            return;
        }

        if (viewModel is CalculationWorkflowViewModel workflow
            && !workflow.IsStarted && !workflow.IsFinished && !cancellationRequested)
        {
            e.Cancel = true;
            cancellationRequested = true;
            Dispatcher.UIThread.Post(() => workflow.CancelWorkflowCommand.Execute(null));
        }
    }
}
