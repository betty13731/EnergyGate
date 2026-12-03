using System.Windows.Controls;
using System.Windows.Threading;
using EnergyGate.Clients.Common.ViewModels.Steampower.Dialogs;

namespace Steampower.Wpf.Views.Dialogs;

public partial class CalculationWorkflowView : UserControl
{
    public CalculationWorkflowView()
    {
        InitializeComponent();
        //DataContextChanged += (_, _) =>
        //{
        //    if (DataContext is CalculationWorkflowViewModel viewModel)
        //    {
        //        viewModel.LogEntries.CollectionChanged += (_, _) =>
        //        {
        //            Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        //            {
        //                if (LogList.Items.Count > 0)
        //                    LogList.ScrollIntoView(LogList.Items[^1]);
        //            });
        //        };
        //    }
        //};
    }
}

