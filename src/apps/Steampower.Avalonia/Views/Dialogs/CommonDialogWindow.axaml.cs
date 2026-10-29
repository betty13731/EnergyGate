using Avalonia.Controls;
using Avalonia.Threading;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.ViewModels.Dialogs;

namespace Steampower.Avalonia.Views.Dialogs;

public partial class CommonDialogWindow : Window
{
    private bool cancellationRequested;

    public CommonDialogWindow(IDialogViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        var hasWidth = !double.IsNaN(viewModel.WindowWidth);
        var hasHeight = !double.IsNaN(viewModel.WindowHeight);
        Width = hasWidth ? viewModel.WindowWidth : 480;
        Height = hasHeight ? viewModel.WindowHeight : 300;
        if (viewModel.MinWindowWidth > 0) MinWidth = viewModel.MinWindowWidth;
        if (viewModel.MinWindowHeight > 0) MinHeight = viewModel.MinWindowHeight;
        if (viewModel.CanResize)
        {
            CanResize = true;
        }
        else
        {
            CanResize = false;
            SizeToContent = (hasWidth, hasHeight) switch
            {
                (false, false) => SizeToContent.WidthAndHeight,
                (true, false) => SizeToContent.Height,
                (false, true) => SizeToContent.Width,
                _ => SizeToContent.Manual
            };
        }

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
