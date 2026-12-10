using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using EnergyGate.Clients.Common.Services.Steampower;
using EnergyGate.Clients.Common.ViewModels.Steampower;
using EnergyGate.Common.Enums;

namespace Steampower.Avalonia.Behaviors;

public class PortSchemeViewBehavior : AvaloniaObject
{
    private static readonly ConditionalWeakTable<Control, BehaviorState> States = new();

    public static readonly AttachedProperty<bool> IsEnabledProperty =
        AvaloniaProperty.RegisterAttached<PortSchemeViewBehavior, Control, bool>("IsEnabled");

    static PortSchemeViewBehavior()
    {
        IsEnabledProperty.Changed.AddClassHandler<Control>(OnIsEnabledChanged);
    }

    public static void SetIsEnabled(Control element, bool value) => element.SetValue(IsEnabledProperty, value);

    public static bool GetIsEnabled(Control element) => element.GetValue(IsEnabledProperty);

    private static void OnIsEnabledChanged(Control control, AvaloniaPropertyChangedEventArgs args)
    {
        if (args.GetNewValue<bool>())
        {
            var state = States.GetValue(control, static owner => new BehaviorState(owner));
            control.AttachedToVisualTree += state.OnAttached;
            control.DetachedFromVisualTree += state.OnDetached;
            control.DataContextChanged += state.OnDataContextChanged;
            if (control.IsAttachedToVisualTree())
                state.Load();
        }
        else if (States.TryGetValue(control, out var state))
        {
            control.AttachedToVisualTree -= state.OnAttached;
            control.DetachedFromVisualTree -= state.OnDetached;
            control.DataContextChanged -= state.OnDataContextChanged;
            state.Detach();
            States.Remove(control);
        }
    }

    private sealed class BehaviorState(Control owner)
    {
        private readonly Control owner = owner;
        private PortSchemeViewModel? viewModel;
        private Grid? pageSurface;
        private Image? schemeImage;
        private RenderedSchemePage? page;

        public void OnAttached(object? sender, VisualTreeAttachmentEventArgs e) => Load();

        public void OnDetached(object? sender, VisualTreeAttachmentEventArgs e) => Detach();

        public void OnDataContextChanged(object? sender, EventArgs e)
        {
            AttachViewModel();
            if (owner.IsAttachedToVisualTree())
                Load();
        }

        public async void Load()
        {
            AttachViewModel();
            if (viewModel is null)
                return;

            try
            {
                pageSurface ??= owner as Grid
                    ?? throw new InvalidOperationException("Port scheme behavior must be attached to a Grid.");
                schemeImage ??= pageSurface.Children.OfType<Image>().FirstOrDefault()
                    ?? throw new InvalidOperationException("The page surface does not contain a scheme image.");
                pageSurface.PointerPressed -= OnPageSurfacePointerPressed;
                pageSurface.PointerPressed += OnPageSurfacePointerPressed;

                page ??= await Task.Run(RenderPage);
                ShowPage(page);
            }
            catch (Exception exception)
            {
                if (pageSurface is not null)
                    pageSurface.PointerPressed -= OnPageSurfacePointerPressed;
                pageSurface = null;
                schemeImage = null;
                viewModel.ReportStatus($"Не удалось загрузить схему предприятия: {exception.Message}", Status.Failed);
            }
        }

        public void Detach()
        {
            if (pageSurface is not null)
                pageSurface.PointerPressed -= OnPageSurfacePointerPressed;
            pageSurface = null;
            schemeImage = null;
            DetachViewModel();
        }

        private void AttachViewModel()
        {
            viewModel = owner.DataContext as PortSchemeViewModel;
        }

        private void DetachViewModel() => viewModel = null;

        private void ShowPage(RenderedSchemePage page)
        {
            if (viewModel is null || schemeImage is null)
                return;

            schemeImage.Source = page.Image;
            viewModel.SetPageSize(page.Width, page.Height);
        }

        private void OnPageSurfacePointerPressed(object? sender, PointerPressedEventArgs e)
        {
            if (viewModel is null || sender is not Grid surface
                || viewModel.SelectedPort is null || viewModel.PageWidth <= 0 || viewModel.PageHeight <= 0)
                return;

            if (e.Source is Control source && source.GetVisualAncestors().Any(ancestor => ancestor is Button))
                return;

            var point = e.GetPosition(surface);
            viewModel.PlaceMarkerCommand.Execute(new SchemePointSelection(
                point.X / viewModel.PageWidth,
                point.Y / viewModel.PageHeight));
            e.Handled = true;
        }

        private static RenderedSchemePage RenderPage()
        {
            var renderedPage = PortSchemePageRenderer.RenderPage();
            return new RenderedSchemePage(renderedPage.ImageData, renderedPage.Width, renderedPage.Height);
        }
    }

    private sealed record RenderedSchemePage(byte[] ImageData, double Width, double Height)
    {
        public Bitmap Image { get; } = LoadBitmap(ImageData);

        private static Bitmap LoadBitmap(byte[] data)
        {
            using var stream = new MemoryStream(data);
            return new Bitmap(stream);
        }
    }
}