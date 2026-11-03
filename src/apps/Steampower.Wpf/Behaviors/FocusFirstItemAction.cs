using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Xaml.Behaviors;

namespace Steampower.Wpf.Behaviors;

public sealed class FocusFirstItemAction : TriggerAction<TabControl>
{
    protected override void Invoke(object parameter)
    {
        if (parameter is SelectionChangedEventArgs args && !ReferenceEquals(args.Source, AssociatedObject))
            return;

        AssociatedObject.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(FocusFirstItemInSelectedTab));
    }

    private void FocusFirstItemInSelectedTab()
    {
        if (AssociatedObject.SelectedContent is not DependencyObject content)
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
        if (tree.ItemContainerGenerator.ContainerFromIndex(0) is TreeViewItem firstTreeItem)
        {
            firstTreeItem.IsSelected = true;
            firstTreeItem.Focus();
        }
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