using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MapControl;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Microsoft.Xaml.Behaviors;
using EnergyGate.Clients.Common.ViewModels;
using EnergyGate.Clients.Common.ViewModels.Steampower;

namespace Steampower.Wpf.Behaviors;

public sealed class PortMapViewBehavior : Behavior<UserControl>
{
    private static readonly JsonSerializerOptions MapJsonOptions = new(JsonSerializerDefaults.Web);
    private PortWorkspaceViewModel? viewModel;
    private Map? portMap;
    private MapItemsControl? portItems;
    private ComboBox? mapProviderSelector;
    private WebView2? yandexMapBrowser;
    private bool yandexInitialized;
    private int? openYandexPortId;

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
        if (yandexMapBrowser?.CoreWebView2 is not null)
            yandexMapBrowser.CoreWebView2.WebMessageReceived -= OnYandexWebMessageReceived;
        DetachViewModel();
        base.OnDetaching();
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        AttachViewModel(AssociatedObject.DataContext as PortWorkspaceViewModel);
        portMap = AssociatedObject.FindName("PortMap") as Map;
        portItems = AssociatedObject.FindName("PortItems") as MapItemsControl;
        mapProviderSelector = AssociatedObject.FindName("MapProviderSelector") as ComboBox;
        yandexMapBrowser = AssociatedObject.FindName("YandexMapBrowser") as WebView2;

        if (portMap is null || portItems is null || mapProviderSelector is null || viewModel is null)
            return;

        portMap.MouseLeftButtonDown += OnMapMouseLeftButtonDown;
        portItems.SelectionChanged += OnPortItemsSelectionChanged;
        mapProviderSelector.SelectionChanged += OnMapProviderSelectionChanged;
        CenterMapOnSelectedPort();
        if (viewModel.SelectedMapProvider == "Yandex")
        {
            await InitializeYandexMapAsync();
            await UpdateYandexMarkersAsync();
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (portMap is not null)
            portMap.MouseLeftButtonDown -= OnMapMouseLeftButtonDown;
        if (portItems is not null)
            portItems.SelectionChanged -= OnPortItemsSelectionChanged;
        if (mapProviderSelector is not null)
            mapProviderSelector.SelectionChanged -= OnMapProviderSelectionChanged;
        portMap = null;
        portItems = null;
        mapProviderSelector = null;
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

    private async void OnMapProviderSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (viewModel?.SelectedMapProvider != "Yandex")
            return;

        await InitializeYandexMapAsync();
        await UpdateYandexMarkersAsync();
    }

    private async Task InitializeYandexMapAsync()
    {
        if (viewModel is null || yandexMapBrowser is null || yandexInitialized)
            return;

        try
        {
            await yandexMapBrowser.EnsureCoreWebView2Async();
            var assetsPath = Path.Combine(AppContext.BaseDirectory, "Assets");
            yandexMapBrowser.CoreWebView2.SetVirtualHostNameToFolderMapping(
                "energygate.local", assetsPath, CoreWebView2HostResourceAccessKind.DenyCors);
            yandexMapBrowser.CoreWebView2.WebMessageReceived += OnYandexWebMessageReceived;
            yandexMapBrowser.Source = new Uri(
                $"https://energygate.local/PortMap.html?apiKey={Uri.EscapeDataString(viewModel.ApiKey)}");
            yandexInitialized = true;
        }
        catch (Exception exception)
        {
            viewModel.ReportStatus($"Не удалось открыть Yandex Maps: {exception.Message}", EnergyGate.Common.Enums.Status.Failed);
        }
    }

    private async void OnYandexWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (viewModel is null)
            return;

        var messageText = e.TryGetWebMessageAsString();
        if (messageText == "map-ready")
        {
            await UpdateYandexMarkersAsync();
            return;
        }

        try
        {
            using var message = JsonDocument.Parse(messageText);
            var root = message.RootElement;
            if (root.TryGetProperty("type", out var type)
                && type.ValueKind == JsonValueKind.String
                && type.GetString() == "port-select"
                && root.TryGetProperty("portId", out var portId)
                && portId.TryGetInt32(out var id))
            {
                openYandexPortId = id;
                await viewModel.SelectPortCommand.ExecuteAsync(id);
                await UpdateYandexMarkersAsync();
                return;
            }

            if (root.TryGetProperty("type", out type)
                && type.ValueKind == JsonValueKind.String
                && type.GetString() == "map-click"
                && root.TryGetProperty("coordinates", out var coordinates)
                && coordinates.ValueKind == JsonValueKind.Array
                && coordinates.GetArrayLength() == 2)
            {
                openYandexPortId = null;
                if (coordinates[0].ValueKind != JsonValueKind.Number || coordinates[1].ValueKind != JsonValueKind.Number)
                    return;

                viewModel.SetPendingCoordinatesCommand.Execute(new GeographicPointSelection(
                    coordinates[0].GetDouble(), coordinates[1].GetDouble()));
                await UpdateYandexMarkersAsync();
            }
        }
        catch (JsonException)
        {
            // WebView messages unrelated to coordinate selection are ignored.
        }
    }

    private async Task UpdateYandexMarkersAsync()
    {
        var webView = yandexMapBrowser?.CoreWebView2;
        if (viewModel is null || webView is null)
            return;

        try
        {
            var markers = JsonSerializer.Serialize(viewModel.MapMarkers, MapJsonOptions);
            var openPortId = JsonSerializer.Serialize(openYandexPortId, MapJsonOptions);
            await webView.ExecuteScriptAsync($"window.setPorts?.({markers}, {openPortId});");
        }
        catch (Exception exception)
        {
            viewModel.ReportStatus($"Не удалось обновить маркеры Yandex Maps: {exception.Message}", EnergyGate.Common.Enums.Status.Failed);
        }
    }

    private void OnMapMouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (sender is not Map map || viewModel is null
            || FindParent<MapItem>(e.OriginalSource as DependencyObject) is not null)
            return;

        var location = map.ViewToLocation(e.GetPosition(map));
        viewModel.SetPendingCoordinatesCommand.Execute(new GeographicPointSelection(
            location.Latitude, Location.NormalizeLongitude(location.Longitude)));
        e.Handled = true;
    }

    private void OnPortItemsSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (portItems?.SelectedItem is DeviceItemViewModel item)
            viewModel?.SelectPortCommand.Execute(item.Id);
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PortWorkspaceViewModel.Ports) or nameof(PortWorkspaceViewModel.SelectedPort))
            CenterMapOnSelectedPort();
        if (e.PropertyName == nameof(PortWorkspaceViewModel.SelectedPort)
            && viewModel?.SelectedPort?.Id != openYandexPortId)
            openYandexPortId = null;
        if (e.PropertyName is nameof(PortWorkspaceViewModel.Ports)
            or nameof(PortWorkspaceViewModel.PendingCoordinates)
            or nameof(PortWorkspaceViewModel.MapMarkers))
            _ = UpdateYandexMarkersAsync();
        if (e.PropertyName == nameof(PortWorkspaceViewModel.SelectedMapProvider) && viewModel?.SelectedMapProvider == "Yandex")
            _ = ActivateYandexMapAsync();
    }

    private async Task ActivateYandexMapAsync()
    {
        await InitializeYandexMapAsync();
        await UpdateYandexMarkersAsync();
    }

    private void CenterMapOnSelectedPort()
    {
        if (portMap is not null && viewModel?.SelectedPortGeographicCoordinates is { Length: 2 } coordinates)
        {
            portMap.TargetCenter = new Location(coordinates[0], coordinates[1]);
            portMap.TargetZoomLevel = 13;
        }
    }

    private static T? FindParent<T>(DependencyObject? child) where T : DependencyObject
    {
        while (child is not null)
        {
            if (child is T result)
                return result;

            child = VisualTreeHelper.GetParent(child);
        }

        return null;
    }
}