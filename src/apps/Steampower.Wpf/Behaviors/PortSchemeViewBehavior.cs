using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Xaml.Behaviors;
using EnergyGate.Clients.Common.ViewModels.Steampower;
using Steampower.Wpf.Services;

namespace Steampower.Wpf.Behaviors;

public sealed class PortSchemeViewBehavior : Behavior<UserControl>
{
    private PortWorkspaceViewModel? viewModel;
    private Grid? pageSurface;
    private Image? schemeImage;
    private IReadOnlyList<RenderedSchemePage>? pages;

    protected override void OnAttached()
    {
        AssociatedObject.Loaded += OnLoaded;
        AssociatedObject.Unloaded += OnUnloaded;
        AssociatedObject.DataContextChanged += OnDataContextChanged;
        AttachViewModel(AssociatedObject.DataContext as PortWorkspaceViewModel);
    }

    protected override void OnDetaching()
    {
        AssociatedObject.Loaded -= OnLoaded;
        AssociatedObject.Unloaded -= OnUnloaded;
        AssociatedObject.DataContextChanged -= OnDataContextChanged;
        DetachViewModel();
        base.OnDetaching();
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        AttachViewModel(AssociatedObject.DataContext as PortWorkspaceViewModel);
        pageSurface = AssociatedObject.FindName("PageSurface") as Grid;
        schemeImage = AssociatedObject.FindName("SchemeImage") as Image;
        if (pageSurface is null || schemeImage is null || viewModel is null)
            return;

        pageSurface.MouseLeftButtonDown += OnPageSurfaceMouseLeftButtonDown;
        try
        {
            pages ??= await Task.Run(PortSchemePdfRenderer.RenderPages);
            viewModel.SetPageCount(pages.Count);
            ShowPage(viewModel.SelectedPageIndex);
        }
        catch (Exception exception)
        {
            viewModel.ReportStatus($"Не удалось загрузить схему предприятия: {exception.Message}", EnergyGate.Common.Enums.Status.Failed);
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (pageSurface is not null)
            pageSurface.MouseLeftButtonDown -= OnPageSurfaceMouseLeftButtonDown;
        pageSurface = null;
        schemeImage = null;
        DetachViewModel();
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e) =>
        AttachViewModel(e.NewValue as PortWorkspaceViewModel);

    private void AttachViewModel(PortWorkspaceViewModel? next)
    {
        DetachViewModel();
        viewModel = next;
        if (viewModel is not null)
            viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    private void DetachViewModel()
    {
        if (viewModel is not null)
            viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        viewModel = null;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PortWorkspaceViewModel.SelectedPageIndex))
            ShowPage(viewModel?.SelectedPageIndex ?? 0);
    }

    private void ShowPage(int pageIndex)
    {
        if (viewModel is null || schemeImage is null || pages is null || pageIndex < 0 || pageIndex >= pages.Count)
            return;

        var page = pages[pageIndex];
        schemeImage.Source = page.Image;
        viewModel.SetPageSize(page.Width, page.Height);
    }

    private void OnPageSurfaceMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (viewModel is null || sender is not FrameworkElement surface
            || viewModel.SelectedPort is null || viewModel.PageWidth <= 0 || viewModel.PageHeight <= 0)
            return;

        var position = e.GetPosition(surface);
        viewModel.PlaceMarkerCommand.Execute(new SchemePointSelection(
            viewModel.SelectedPageIndex,
            position.X / viewModel.PageWidth,
            position.Y / viewModel.PageHeight));
        e.Handled = true;
    }
}