using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Xaml.Behaviors;
using EnergyGate.Clients.Common.ViewModels.Steampower;
using Steampower.Wpf.Services;

namespace Steampower.Wpf.Behaviors;

public sealed class PortSchemeViewBehavior : Behavior<UserControl>
{
    private PortSchemeViewModel? viewModel;
    private Grid? pageSurface;
    private Image? schemeImage;
    private RenderedSchemePage? page;

    protected override void OnAttached()
    {
        AssociatedObject.Loaded += OnLoaded;
        AssociatedObject.Unloaded += OnUnloaded;
        AssociatedObject.DataContextChanged += OnDataContextChanged;
        viewModel = AssociatedObject.DataContext as PortSchemeViewModel;
    }

    protected override void OnDetaching()
    {
        AssociatedObject.Loaded -= OnLoaded;
        AssociatedObject.Unloaded -= OnUnloaded;
        AssociatedObject.DataContextChanged -= OnDataContextChanged;
        viewModel = null;
        base.OnDetaching();
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        viewModel = AssociatedObject.DataContext as PortSchemeViewModel;
        pageSurface = AssociatedObject.FindName("PageSurface") as Grid;
        schemeImage = AssociatedObject.FindName("SchemeImage") as Image;
        if (pageSurface is null || schemeImage is null || viewModel is null)
            return;

        pageSurface.MouseLeftButtonDown += OnPageSurfaceMouseLeftButtonDown;
        try
        {
            page ??= await Task.Run(PortSchemePdfRenderer.RenderPage);
            ShowPage(page);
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
        viewModel = null;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        viewModel = e.NewValue as PortSchemeViewModel;
        if (page is not null)
            ShowPage(page);
    }

    private void ShowPage(RenderedSchemePage page)
    {
        if (viewModel is null || schemeImage is null)
            return;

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
            position.X / viewModel.PageWidth,
            position.Y / viewModel.PageHeight));
        e.Handled = true;
    }
}