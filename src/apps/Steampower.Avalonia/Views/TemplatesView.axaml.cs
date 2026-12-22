using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using EnergyGate.Clients.Common.ViewModels.Steampower;

namespace Steampower.Avalonia.Views;

public partial class TemplatesView : UserControl
{
    private const double DragThreshold = 6;

    private NodeViewModel? draggedNode;
    private Point dragStart;
    private PointerPressedEventArgs? pressedArgs;
    private bool dragging;

    public TemplatesView()
    {
        InitializeComponent();
        TemplateTree.AddHandler(PointerPressedEvent, BeginDrag, RoutingStrategies.Tunnel);
        TemplateTree.AddHandler(PointerMovedEvent, ContinueDrag, RoutingStrategies.Tunnel);
        TemplateTree.AddHandler(PointerReleasedEvent, EndDrag, RoutingStrategies.Tunnel);
        TemplateTree.AddHandler(DragDrop.DragOverEvent, DragOver);
        TemplateTree.AddHandler(DragDrop.DropEvent, Drop);
    }

    private void BeginDrag(object? sender, PointerPressedEventArgs e)
    {
        draggedNode = null;
        if (!e.GetCurrentPoint(TemplateTree).Properties.IsLeftButtonPressed) return;
        if (FindAncestor<Button>(e.Source) is not null) return;
        if (FindAncestor<TreeViewItem>(e.Source) is not { DataContext: NodeViewModel node }) return;

        draggedNode = node;
        pressedArgs = e;
        dragStart = e.GetPosition(TemplateTree);
    }

    private async void ContinueDrag(object? sender, PointerEventArgs e)
    {
        if (draggedNode is null || pressedArgs is null || dragging || !e.GetCurrentPoint(TemplateTree).Properties.IsLeftButtonPressed) return;
        var position = e.GetPosition(TemplateTree);
        if (Math.Abs(position.X - dragStart.X) < DragThreshold && Math.Abs(position.Y - dragStart.Y) < DragThreshold) return;

        dragging = true;
        try
        {
            var transfer = new DataTransfer();
            transfer.Add(DataTransferItem.CreateText(draggedNode.Name ?? string.Empty));
            await DragDrop.DoDragDropAsync(pressedArgs, transfer, DragDropEffects.Move);
        }
        finally
        {
            dragging = false;
            draggedNode = null;
            pressedArgs = null;
        }
    }

    private void EndDrag(object? sender, PointerReleasedEventArgs e)
    {
        if (!dragging) draggedNode = null;
    }

    private void DragOver(object? sender, DragEventArgs e)
    {
        if (draggedNode is null || DataContext is not TemplatesViewModel viewModel)
        {
            e.DragEffects = DragDropEffects.None;
            return;
        }

        var target = FindAncestor<TreeViewItem>(e.Source)?.DataContext as NodeViewModel;
        var request = new NodeMoveRequest(draggedNode, target);
        e.DragEffects = viewModel.MoveNodeCommand.CanExecute(request) ? DragDropEffects.Move : DragDropEffects.None;
    }

    private void Drop(object? sender, DragEventArgs e)
    {
        if (draggedNode is null || DataContext is not TemplatesViewModel viewModel) return;

        var target = FindAncestor<TreeViewItem>(e.Source)?.DataContext as NodeViewModel;
        var request = new NodeMoveRequest(draggedNode, target);
        if (viewModel.MoveNodeCommand.CanExecute(request))
            viewModel.MoveNodeCommand.Execute(request);
    }

    private static T? FindAncestor<T>(object? source) where T : class
    {
        for (var current = source as Visual; current is not null; current = current.GetVisualParent())
        {
            if (current is T match) return match;
        }

        return null;
    }
}
