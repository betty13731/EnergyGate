using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Steampower.Wpf.ViewModels;
using MapControl;
using Microsoft.Web.WebView2.Core;

namespace Steampower.Wpf.Views;

/// <summary>Показывает порты, сетевую доступность и позволяет выбрать координаты перед сохранением.</summary>
public partial class PortMapView : UserControl
{
    private static readonly JsonSerializerOptions MapJsonOptions = new(JsonSerializerDefaults.Web);
    private PortMapViewModel? _viewModel;
    private bool _yandexInitialized;

    public PortMapView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        Loaded += OnLoaded;
    }

    public PortMapView(PortMapViewModel viewModel) : this() => DataContext = viewModel;

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is PortMapViewModel oldViewModel)
            oldViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _viewModel = e.NewValue as PortMapViewModel;
        if (_viewModel is not null)
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_viewModel is null)
            return;

        await _viewModel.RefreshCommand.ExecuteAsync(null);
        CenterMapOnSelectedPort();
    }

    private async Task InitializeYandexMapAsync()
    {
        var viewModel = _viewModel;
        if (viewModel is null)
            return;

        if (_yandexInitialized)
            return;

        try
        {
            await YandexMapBrowser.EnsureCoreWebView2Async();
            var assetsPath = Path.Combine(AppContext.BaseDirectory, "Assets");
            YandexMapBrowser.CoreWebView2.SetVirtualHostNameToFolderMapping(
                "energygate.local", assetsPath, CoreWebView2HostResourceAccessKind.DenyCors);
            YandexMapBrowser.CoreWebView2.WebMessageReceived += OnYandexWebMessageReceived;
            YandexMapBrowser.Source = new Uri(
                $"https://energygate.local/PortMap.html?apiKey={Uri.EscapeDataString(viewModel.ApiKey)}");
            _yandexInitialized = true;
        }
        catch (Exception exception)
        {
            viewModel.StatusMessage = $"Не удалось открыть Yandex Maps: {exception.Message}";
        }
    }

    private async void OnYandexWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        var viewModel = _viewModel;
        if (viewModel is null)
            return;

        if (e.TryGetWebMessageAsString() == "map-ready")
        {
            await UpdateYandexMarkersAsync();
            return;
        }

        try
        {
            using var message = JsonDocument.Parse(e.TryGetWebMessageAsString());
            if (message.RootElement.TryGetProperty("type", out var type)
                && type.GetString() == "map-click"
                && message.RootElement.TryGetProperty("coordinates", out var coordinates)
                && coordinates.GetArrayLength() == 2)
            {
                viewModel.SetPendingCoordinates(coordinates[0].GetDouble(), coordinates[1].GetDouble());
                await UpdateYandexMarkersAsync();
            }
        }
        catch (JsonException)
        {
            // Ignore messages that are not coordinate selections.
        }
    }

    private async void MapProviderSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || MapProviderSelector.SelectedItem is not ComboBoxItem item)
            return;

        var isYandex = string.Equals(item.Tag?.ToString(), "Yandex", StringComparison.Ordinal);
        NativeMapView.Visibility = isYandex ? Visibility.Collapsed : Visibility.Visible;
        YandexMapView.Visibility = isYandex ? Visibility.Visible : Visibility.Collapsed;
        if (isYandex)
        {
            await InitializeYandexMapAsync();
            await UpdateYandexMarkersAsync();
        }
    }

    private async Task UpdateYandexMarkersAsync()
    {
        var viewModel = _viewModel;
        var webView = YandexMapBrowser.CoreWebView2;
        if (viewModel is null || webView is null)
            return;

        var markers = JsonSerializer.Serialize(viewModel.MapMarkers, MapJsonOptions);
        await webView.ExecuteScriptAsync($"window.setPorts?.({markers});");
    }

    private void MapMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not MapControl.Map map)
            return;

        if (FindParent<MapItem>(e.OriginalSource as DependencyObject) is not null)
            return;

        var location = map.ViewToLocation(e.GetPosition(map));
        _viewModel?.SetPendingCoordinates(location.Latitude, Location.NormalizeLongitude(location.Longitude));
        e.Handled = true;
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

    private void PortItemsSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (PortItems.SelectedItem is PortMapItem item)
            _viewModel?.SelectPort(item.Id);
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PortMapViewModel.Ports) or nameof(PortMapViewModel.SelectedPort))
            CenterMapOnSelectedPort();
        if (e.PropertyName is nameof(PortMapViewModel.Ports) or nameof(PortMapViewModel.PendingCoordinates))
            _ = UpdateYandexMarkersAsync();
    }

    private void CenterMapOnSelectedPort()
    {
        if (_viewModel?.SelectedPort?.MapLocation is Location location)
        {
            PortMap.TargetCenter = location;
            PortMap.TargetZoomLevel = 13;
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_viewModel is not null)
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        if (YandexMapBrowser.CoreWebView2 is not null)
            YandexMapBrowser.CoreWebView2.WebMessageReceived -= OnYandexWebMessageReceived;
    }
}

