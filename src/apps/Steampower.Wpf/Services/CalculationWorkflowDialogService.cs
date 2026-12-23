using System.Windows;
using System.Windows.Threading;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Abstractions.Interfaces.Steampower;
using EnergyGate.Clients.Common.ViewModels.Dialogs;
using EnergyGate.Clients.Common.ViewModels.Steampower.Dialogs;
using EnergyGate.Core.BusinessLogic.Contracts;
using Steampower.Wpf.Views.Dialogs;

namespace Steampower.Wpf.Services;

/// <summary>Показывает окно выбора структуры и прогресса расчёта.</summary>
public class CalculationWorkflowDialogService : ICalculationWorkflowDialogService
{
    public async Task RunAsync(string title, IReadOnlyList<string> stages, SteampowerPeriodPrecheckResult precheck, bool publish, Func<ICalculationWorkflowSession, Task> workflow)
    {
        var dispatcher = Application.Current?.Dispatcher
            ?? throw new InvalidOperationException("Для диалога расчёта недоступен UI Dispatcher.");
        var viewModel = new CalculationWorkflowViewModel(title, stages, precheck, publish, workflow, new DispatcherSynchronizationContext(dispatcher));
        var window = new CommonDialogWindow(viewModel);
        var dialogTask = window.ShowAsync();
        try
        {
            await viewModel.RunWhenReadyAsync();
        }
        finally
        {
            if (window.IsVisible) window.Close();
            await dialogTask;
        }
    }

    public async Task<bool> ConfirmAsync(string title, string message) =>
        await new CommonDialogWindow(new MessageDialogViewModel(title, message, isConfirmation: true)).ShowAsync() == true;

    public async Task ShowInformationAsync(string title, string message) =>
        _ = await new CommonDialogWindow(new MessageDialogViewModel(title, message)).ShowAsync();

    public async Task ShowWarningAsync(string title, string message) =>
        _ = await new CommonDialogWindow(new MessageDialogViewModel(title, message, isWarning: true)).ShowAsync();
}
