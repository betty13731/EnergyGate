using System.Collections.ObjectModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnergyGate.Common.Abstractions;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using MapControl;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Steampower.Wpf.ViewModels;

/// <summary>Загружает порты, проверяет их доступность и подготавливает координаты карты.</summary>
public partial class PortMapViewModel : ObservableObject
{
    private readonly IVirtualPortService _virtualPortService;
    private readonly IConfiguration _configuration;
    private readonly ILogger<PortMapViewModel> _logger;

    [ObservableProperty]
    private ObservableCollection<PortMapItem> _ports = new();

    [ObservableProperty]
    private bool _isRefreshing;

    [ObservableProperty]
    private string _statusMessage = "Нажмите «Обновить», чтобы проверить доступность портов.";

    [ObservableProperty]
    private PortMapItem? _selectedPort;

    [ObservableProperty]
    private double[]? _pendingCoordinates;

    public PortMapViewModel(
        IVirtualPortService virtualPortService,
        IConfiguration configuration,
        ILogger<PortMapViewModel> logger)
    {
        _virtualPortService = virtualPortService;
        _configuration = configuration;
        _logger = logger;
    }

    public string ApiKey => _configuration["YandexMaps:ApiKey"] ?? string.Empty;
    public IEnumerable<PortMapItem> LocatedPorts => Ports.Where(port => port.Coordinates is not null);

    public IReadOnlyList<MapMarker> MapMarkers
    {
        get
        {
            var markers = Ports
                .Where(port => port.Coordinates is { Length: 2 })
                .Select(port => new MapMarker(port.Name, port.Address ?? string.Empty, port.Availability,
                    port.IsOnline, port.Coordinates!))
                .ToList();

            if (PendingCoordinates is { Length: 2 } coordinates)
                markers.Add(new MapMarker(SelectedPort?.Name ?? "Новая позиция", SelectedPort?.Address ?? string.Empty,
                    "Координаты не сохранены", false, coordinates, true));

            return markers;
        }
    }

    public Location? PendingLocation => PendingCoordinates is { Length: 2 }
        ? new Location(PendingCoordinates[0], PendingCoordinates[1])
        : null;

    public bool HasPendingCoordinates => PendingCoordinates is { Length: 2 };

    public void SelectPort(int portId)
    {
        SelectedPort = Ports.FirstOrDefault(port => port.Id == portId);
    }

    partial void OnPortsChanged(ObservableCollection<PortMapItem> value)
    {
        OnPropertyChanged(nameof(LocatedPorts));
        OnPropertyChanged(nameof(MapMarkers));
    }

    partial void OnSelectedPortChanged(PortMapItem? value)
    {
        PendingCoordinates = null;
        SaveCoordinatesCommand.NotifyCanExecuteChanged();
    }

    partial void OnPendingCoordinatesChanged(double[]? value)
    {
        OnPropertyChanged(nameof(PendingLocation));
        OnPropertyChanged(nameof(HasPendingCoordinates));
        OnPropertyChanged(nameof(MapMarkers));
        SaveCoordinatesCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsRefreshingChanged(bool value) => SaveCoordinatesCommand.NotifyCanExecuteChanged();

    public void SetPendingCoordinates(double latitude, double longitude)
    {
        if (SelectedPort is null)
        {
            StatusMessage = "Сначала выберите порт в списке.";
            return;
        }

        if (!double.IsFinite(latitude) || !double.IsFinite(longitude)
            || latitude is < -90 or > 90 || longitude is < -180 or > 180)
        {
            StatusMessage = "Карта вернула некорректные координаты.";
            return;
        }

        PendingCoordinates = new[] { latitude, longitude };
        StatusMessage = $"Выбрана позиция для порта «{SelectedPort.Name}». Нажмите «Сохранить координаты» для записи в БД.";
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        if (IsRefreshing)
        {
            return;
        }

        IsRefreshing = true;
        StatusMessage = "Загрузка портов и проверка сети…";

        try
        {
            var ports = await _virtualPortService.GetAllPorts();
            var portList = ports?.ToList() ?? new List<EnergyGate.Core.BusinessLogic.Contracts.VirtualPortDto>();
            using var semaphore = new SemaphoreSlim(8);
            var items = await Task.WhenAll(portList.Select(async port =>
            {
                await semaphore.WaitAsync();
                try
                {
                    var status = string.IsNullOrWhiteSpace(port.NetAddress)
                        ? null
                        : await NetExtensions.GetIPStatus(port.NetAddress);
                    var isOnline = status?.ObjStatus == Status.Success;
                    var availability = string.IsNullOrWhiteSpace(port.NetAddress)
                        ? "IP-адрес не задан"
                        : status?.Message ?? status?.ObjStatus.ToString() ?? "Нет ответа";

                    return new PortMapItem(
                        port.Id,
                        string.IsNullOrWhiteSpace(port.Alias) ? port.Name : port.Alias,
                        port.NetAddress,
                        availability,
                        isOnline,
                        port.CoordinatesJson,
                        ParseCoordinates(port.CoordinatesJson));
                }
                finally
                {
                    semaphore.Release();
                }
            }));

            var selectedPortId = SelectedPort?.Id;
            Ports = new ObservableCollection<PortMapItem>(items.OrderBy(item => item.Name));
            SelectedPort = Ports.FirstOrDefault(port => port.Id == selectedPortId) ?? Ports.FirstOrDefault();
            var located = items.Count(item => item.Coordinates is not null);
            StatusMessage = $"Портов: {items.Length}; с координатами: {located}; доступны: {items.Count(item => item.IsOnline)}.";
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Не удалось загрузить порты и проверить их доступность.");
            StatusMessage = $"Ошибка загрузки портов: {exception.Message}";
        }
        finally
        {
            IsRefreshing = false;
        }
    }

    private bool CanSaveCoordinates() => SelectedPort is not null && PendingCoordinates is { Length: 2 } && !IsRefreshing;

    [RelayCommand(CanExecute = nameof(CanSaveCoordinates))]
    private async Task SaveCoordinatesAsync()
    {
        if (SelectedPort is null || PendingCoordinates is not { Length: 2 } coordinates)
        {
            return;
        }

        var selectedPort = SelectedPort;
        var coordinatesJson = JsonSerializer.Serialize(coordinates);
        IsRefreshing = true;

        try
        {
            await _virtualPortService.UpdatePortCoordinates(selectedPort.Id, coordinatesJson);

            var updatedPort = selectedPort with
            {
                CoordinatesJson = coordinatesJson,
                Coordinates = coordinates
            };
            Ports = new ObservableCollection<PortMapItem>(Ports.Select(port =>
                port.Id == updatedPort.Id ? updatedPort : port));
            SelectedPort = updatedPort;
            StatusMessage = $"Координаты порта «{updatedPort.Name}» сохранены.";
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Не удалось сохранить координаты порта {PortId}.", selectedPort.Id);
            StatusMessage = $"Не удалось сохранить координаты: {exception.Message}";
        }
        finally
        {
            IsRefreshing = false;
        }
    }

    private static double[]? ParseCoordinates(string? coordinatesJson)
    {
        if (string.IsNullOrWhiteSpace(coordinatesJson))
        {
            return null;
        }

        try
        {
            var coordinates = JsonSerializer.Deserialize<double[]>(coordinatesJson);
            return coordinates is { Length: 2 }
                   && double.IsFinite(coordinates[0])
                   && double.IsFinite(coordinates[1])
                   && coordinates[0] is >= -90 and <= 90
                   && coordinates[1] is >= -180 and <= 180
                ? coordinates
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

public sealed record PortMapItem(
    int Id,
    string Name,
    string? Address,
    string Availability,
    bool IsOnline,
    string? CoordinatesJson,
    double[]? Coordinates)
{
    public string StatusLabel => IsOnline ? "Доступен" : "Недоступен";
    public Location? MapLocation => Coordinates is { Length: 2 }
        ? new Location(Coordinates[0], Coordinates[1])
        : null;
}

public sealed record MapMarker(
    string Name,
    string Address,
    string Availability,
    bool IsOnline,
    double[] Coordinates,
    bool IsPending = false)
{
    [JsonIgnore]
    public Location MapLocation => new(Coordinates[0], Coordinates[1]);
}
