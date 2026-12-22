using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using EnergyGate.Clients.Common.ViewModels.Steampower;

namespace Steampower.Wpf.Views;

public static class TreeViewDragDropBehavior
{
    public static readonly DependencyProperty MoveCommandProperty = DependencyProperty.RegisterAttached(
        "MoveCommand", typeof(ICommand), typeof(TreeViewDragDropBehavior), new PropertyMetadata(null, OnMoveCommandChanged));

    private static NodeViewModel? draggedNode;

    public static void SetMoveCommand(DependencyObject element, ICommand? value) => element.SetValue(MoveCommandProperty, value);
    public static ICommand? GetMoveCommand(DependencyObject element) => (ICommand?)element.GetValue(MoveCommandProperty);

    private static void OnMoveCommandChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        if (element is not TreeView treeView) return;
        if (e.OldValue is not null)
        {
            treeView.PreviewMouseLeftButtonDown -= BeginDrag;
            treeView.Drop -= Drop;
        }
        if (e.NewValue is not null)
        {
            treeView.PreviewMouseLeftButtonDown += BeginDrag;
            treeView.Drop += Drop;
        }
    }

    private static void BeginDrag(object sender, MouseButtonEventArgs e)
    {
        if (FindAncestor<ToggleButton>(e.OriginalSource as DependencyObject) is not null) return;
        if (sender is not TreeView treeView || FindItem(e.OriginalSource as DependencyObject) is not { DataContext: NodeViewModel node }) return;
        draggedNode = node;
        try { DragDrop.DoDragDrop(treeView, node, DragDropEffects.Move); }
        finally { draggedNode = null; }
    }

    private static void Drop(object sender, DragEventArgs e)
    {
        if (sender is not TreeView treeView || draggedNode is null) return;
        var command = GetMoveCommand(treeView);
        var target = FindItem(e.OriginalSource as DependencyObject)?.DataContext as NodeViewModel;
        var request = new NodeMoveRequest(draggedNode, target);
        if (command?.CanExecute(request) == true) command.Execute(request);
    }

    private static TreeViewItem? FindItem(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is TreeViewItem item) return item;
            source = VisualTreeHelper.GetParent(source);
        }
        return null;
    }

    private static T? FindAncestor<T>(DependencyObject? source) where T : DependencyObject
    {
        while (source is not null)
        {
            if (source is T ancestor) return ancestor;
            source = VisualTreeHelper.GetParent(source);
        }

        return null;
    }
}
