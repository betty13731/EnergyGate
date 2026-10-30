using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using EnergyGate.Clients.Common.ViewModels.Steampower;
using Steampower.Wpf.ViewModels;

namespace Steampower.Wpf;

/// <summary>Главное окно WPF-клиента Steampower.</summary>
public partial class MainWindow : Window
{
    public MainWindow(PortMapViewModel portMapViewModel)
    {
        InitializeComponent();
        portMapView.DataContext = portMapViewModel;
        DataContextChanged += OnDataContextChanged;
        Closed += (_, _) =>
        {
            if (DataContext is SteampowerViewModel viewModel)
                viewModel.CalculationResultApplied -= OnCalculationResultApplied;
        };
    }

    private void OnTabSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ReferenceEquals(e.Source, sender) || sender is not TabControl tabControl)
            return;

        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => FocusFirstItemInSelectedTab(tabControl)));
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is SteampowerViewModel oldViewModel)
            oldViewModel.CalculationResultApplied -= OnCalculationResultApplied;
        if (e.NewValue is SteampowerViewModel newViewModel)
            newViewModel.CalculationResultApplied += OnCalculationResultApplied;
    }

    private void OnCalculationResultApplied(object? sender, EventArgs e) =>
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
        {
            var tabControl = FindVisualChild<TabControl>(this);
            if (tabControl is not null)
                FocusFirstItemInSelectedTab(tabControl);
        }));

    private static void FocusFirstItemInSelectedTab(TabControl tabControl)
    {
        if (tabControl.SelectedContent is not DependencyObject content)
            return;

        var grid = FindVisualChild<DataGrid>(content);
        if (grid is not null && grid.Items.Count > 0 && grid.Columns.Count > 0)
        {
            var firstItem = grid.Items[0];
            grid.SelectedIndex = 0;
            grid.CurrentCell = new DataGridCellInfo(firstItem, grid.Columns[0]);
            grid.ScrollIntoView(firstItem, grid.Columns[0]);
            grid.Focus();
            return;
        }

        var tree = FindVisualChild<TreeView>(content);
        if (tree is null || tree.Items.Count == 0)
            return;

        tree.UpdateLayout();
        if (tree.ItemContainerGenerator.ContainerFromIndex(0) is not TreeViewItem firstTreeItem)
            return;

        firstTreeItem.IsSelected = true;
        firstTreeItem.Focus();
    }

    private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is T result)
                return result;

            var descendant = FindVisualChild<T>(child);
            if (descendant is not null)
                return descendant;
        }

        return null;
    }
}
