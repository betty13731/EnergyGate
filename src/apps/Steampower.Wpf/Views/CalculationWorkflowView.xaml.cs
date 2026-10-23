using System.Windows.Controls;
using EnergyGate.Clients.Common.ViewModels.Steampower;

namespace Steampower.Wpf.Views;

public partial class CalculationWorkflowView : UserControl
{
    public CalculationWorkflowView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is CalculationWorkflowViewModel viewModel)
            {
                viewModel.LogEntries.CollectionChanged += (_, _) =>
                {
                    if (LogList.Items.Count > 0)
                        LogList.ScrollIntoView(LogList.Items[^1]);
                };
            }
        };
    }
}

