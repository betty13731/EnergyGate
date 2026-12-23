using System.Windows;
using System.Windows.Input;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.ViewModels.Steampower.Dialogs;

namespace Steampower.Wpf.Views.Dialogs;

public partial class CommonDialogWindow : Window
{
    private readonly IDialogViewModel viewModel;
    private bool cancellationRequested;

    public bool? CloseResult { get; private set; }

    public CommonDialogWindow(IDialogViewModel viewModel)
    {
        InitializeComponent();
        this.viewModel = viewModel;
        Owner = Application.Current?.MainWindow;
        DataContext = viewModel;

        if (viewModel.CanResize)
        {
            ResizeMode = ResizeMode.CanResize;
        }
        else
        {
            ResizeMode = ResizeMode.NoResize;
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

        PreviewKeyDown += (_, eventArgs) =>
        {
            if (eventArgs.Key != Key.Escape) return;
            if (viewModel is CalculationWorkflowViewModel workflow)
            {
                RequestWorkflowCancellation(workflow);
                eventArgs.Handled = true;
            }
            else if (viewModel.ShowCancelButton)
            {
                viewModel.CancelCommand.Execute(null);
                eventArgs.Handled = true;
            }
        };

        Closing += (_, e) =>
        {
            if (!viewModel.CanClose)
            {
                e.Cancel = true;
                if (viewModel is CalculationWorkflowViewModel runningWorkflow)
                    RequestWorkflowCancellation(runningWorkflow);
                return;
            }

            if (viewModel is CalculationWorkflowViewModel workflow
                && !workflow.IsStarted && !workflow.IsFinished && !cancellationRequested)
            {
                e.Cancel = true;
                RequestWorkflowCancellation(workflow);
            }
        };
    }

    public async Task<bool?> ShowAsync()
    {
        var owner = Owner;
        var ownerWasEnabled = owner?.IsEnabled;
        var closed = new TaskCompletionSource<bool?>(TaskCreationOptions.RunContinuationsAsynchronously);
        EventHandler closedHandler = (_, _) => closed.TrySetResult(CloseResult);
        Closed += closedHandler;

        if (owner is not null) owner.IsEnabled = false;
        try
        {
            Show();
            return await closed.Task;
        }
        finally
        {
            Closed -= closedHandler;
            if (owner is not null && !owner.Dispatcher.HasShutdownStarted)
                owner.IsEnabled = ownerWasEnabled ?? true;
        }
    }

    private void OnCloseRequested(bool? result)
    {
        void CloseWindow()
        {
            CloseResult = result;
            if (IsVisible) Close();
        }

        if (Dispatcher.CheckAccess()) CloseWindow();
        else Dispatcher.BeginInvoke(CloseWindow);
    }

    private void RequestWorkflowCancellation(CalculationWorkflowViewModel workflow)
    {
        if (cancellationRequested) return;
        cancellationRequested = true;
        Dispatcher.BeginInvoke(() => workflow.CancelWorkflowCommand.Execute(null));
    }
}

