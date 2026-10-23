using System.Windows;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.ViewModels.Steampower;
using Steampower.Wpf.Views;

namespace Steampower.Wpf.Services;

public class CalculationWorkflowDialogService : ICalculationWorkflowDialogService
{
    public async Task RunAsync(string title, IReadOnlyList<string> stages, Func<ICalculationWorkflowSession, Task> workflow)
    {
        var viewModel = new CalculationWorkflowViewModel(title, stages, workflow);
        var window = new CommonDialogWindow(viewModel);
        window.ShowDialog();
        await viewModel.WorkflowCompletion;
    }

    public bool Confirm(string title, string message) =>
        MessageBox.Show(Application.Current?.MainWindow, message, title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    public void ShowInformation(string title, string message) =>
        MessageBox.Show(Application.Current?.MainWindow, message, title, MessageBoxButton.OK, MessageBoxImage.Information);

    public void ShowWarning(string title, string message) =>
        MessageBox.Show(Application.Current?.MainWindow, message, title, MessageBoxButton.OK, MessageBoxImage.Warning);
}
