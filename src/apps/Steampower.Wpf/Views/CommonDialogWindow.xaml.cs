using System.Windows;
using EnergyGate.Clients.Common.Abstractions.Interfaces;

namespace Steampower.Wpf.Views;

public partial class CommonDialogWindow : Window
{
    public CommonDialogWindow(IDialogViewModel viewModel)
    {
        InitializeComponent();
        Owner = Application.Current?.MainWindow;
        DataContext = viewModel;

        if (viewModel.CanResize)
        {
            ResizeMode = ResizeMode.CanResize;
            if (!double.IsNaN(viewModel.WindowWidth)) Width = viewModel.WindowWidth;
            if (!double.IsNaN(viewModel.WindowHeight)) Height = viewModel.WindowHeight;
            if (viewModel.MinWindowWidth > 0) MinWidth = viewModel.MinWindowWidth;
            if (viewModel.MinWindowHeight > 0) MinHeight = viewModel.MinWindowHeight;
        }
        else
        {
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;
        }

        viewModel.CloseRequested += result =>
        {
            if (IsVisible && !Dispatcher.HasShutdownStarted)
            {
                DialogResult = result;
            }
            else
            {
                Close();
            }
        };

        Closing += (_, e) =>
        {
            if (!viewModel.CanClose)
            {
                e.Cancel = true;
            }
        };
    }
}

