using System.Collections.ObjectModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using EnergyGate.Common.Abstractions;
using EnergyGate.Common.Enums;
using EnergyGate.Clients.Common.Messages.Steampower;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Clients.Common.ViewModels;
using EnergyGate.Core.BusinessLogic.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace EnergyGate.Clients.Common.ViewModels.Steampower;

public enum PortViewProvider
{
    Schematic,
    GeographicMap
}

/// <summary>Объединяет выбор представления и команды привязки координат портов.</summary>
public partial class PortWorkspaceViewModel : ObservableObject
{
    private readonly IMessenger messenger;
    private readonly IConfiguration configuration;
    private readonly ILogger<PortWorkspaceViewModel> logger;
    private readonly Dictionary<int, TaskCompletionSource> counterLoads = [];
    private bool hasLoaded;
    private Guid availabilityCheckId;
    private int availabilityChecksRemaining;

    [ObservableProperty]
    private ObservableCollection<DeviceItemViewModel> ports = [];

    [ObservableProperty]
    private DeviceItemViewModel? selectedPort;

    [ObservableProperty]
    private PortViewProvider selectedViewProvider = PortViewProvider.Schematic;

    [ObservableProperty]
    private string selectedMapProvider = "Native";

    [ObservableProperty]
    private double[]? pendingCoordinates;

    [ObservableProperty]
    private SchemePointSelection? pendingSchematicPoint;

    [ObservableProperty]
    private int selectedPageIndex;

    [ObservableProperty]
    private int pageCount = 1;

    [ObservableProperty]
    private double pageWidth = 1;

    [ObservableProperty]
    private double pageHeight = 1;

    [ObservableProperty]
    private bool isBusy;

    public PortWorkspaceViewModel(
        IMessenger messenger,
        IConfiguration configuration,
        ILogger<PortWorkspaceViewModel> logger)
    {
        this.messenger = messenger;
        this.configuration = configuration;
        this.logger = logger;
        this.messenger.Register<SteampowerPortAvailabilityChangedMessage>(this, (_, message) => Receive(message));
    }

    public string ApiKey => configuration["YandexMaps:ApiKey"] ?? string.Empty;
    public string PageDisplay => $"Страница {SelectedPageIndex + 1} из {PageCount}";
    public bool HasMultiplePages => PageCount > 1;
    public bool HasPendingCoordinates => PendingCoordinates is { Length: 2 };
    public IEnumerable<DeviceItemViewModel> LocatedPorts => Ports.Where(port => GetCoordinates(port).Geographic is { Length: 2 });
    public double[]? SelectedPortGeographicCoordinates => SelectedPort is null
        ? null
        : GetCoordinates(SelectedPort).Geographic;

    public IReadOnlyList<MapMarker> MapMarkers
    {
        get
        {
            var markers = LocatedPorts
                .Select(port => new MapMarker(port.Id, port.Description ?? string.Empty, port.NetAddress,
                    port.Message ?? string.Empty, port.IsOnline, GetCoordinates(port).Geographic!,
                    port.Children.Select(counter => new CounterMarker(counter.Description ?? string.Empty, counter.IsOnline)).ToArray(),
                    port.AvailableCounterCount, port.UnavailableCounterCount))
                .ToList();

            if (PendingCoordinates is { Length: 2 } coordinates)
                markers.Add(new MapMarker(SelectedPort?.Id ?? 0, SelectedPort?.Description ?? "Новая позиция",
                    SelectedPort?.NetAddress ?? string.Empty, "Координаты не сохранены", false, coordinates, [], 0, 0, true));

            return markers;
        }
    }

    public IReadOnlyList<PortSchemeMarker> VisibleMarkers
    {
        get
        {
            var markers = Ports
                .Select(port => (Port: port, Coordinates: GetCoordinates(port)))
                .Where(item => item.Coordinates.Schematic?.PageIndex == SelectedPageIndex)
                .Select(item => new PortSchemeMarker(item.Port.Description ?? string.Empty,
                    item.Coordinates.Schematic!.X * PageWidth,
                    item.Coordinates.Schematic.Y * PageHeight,
                    false,
                    item.Port.Id,
                    item.Port.Status,
                    item.Port.Message ?? string.Empty,
                    item.Port.Children.Select(counter => new CounterMarker(counter.Description ?? string.Empty, counter.IsOnline)).ToArray(),
                    item.Port.AvailableCounterCount,
                    item.Port.UnavailableCounterCount))
                .ToList();

            if (PendingSchematicPoint is { PageIndex: var pageIndex } pending && pageIndex == SelectedPageIndex)
                markers.Add(new PortSchemeMarker(SelectedPort?.Description ?? "Новая позиция",
                    pending.X * PageWidth, pending.Y * PageHeight, true, SelectedPort?.Id ?? 0,
                    Status.Unknown, "Координаты не сохранены", [], 0, 0));

            return markers;
        }
    }

    partial void OnPortsChanged(ObservableCollection<DeviceItemViewModel> value)
    {
        OnPropertyChanged(nameof(LocatedPorts));
        OnPropertyChanged(nameof(MapMarkers));
        OnPropertyChanged(nameof(VisibleMarkers));
    }

    partial void OnSelectedPortChanged(DeviceItemViewModel? value)
    {
        foreach (var port in Ports)
            port.IsCountersPopupOpen = false;
        PendingCoordinates = null;
        PendingSchematicPoint = null;
        OnPropertyChanged(nameof(SelectedPortGeographicCoordinates));
        SaveCoordinatesCommand.NotifyCanExecuteChanged();
        ClearCoordinatesCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(MapMarkers));
        OnPropertyChanged(nameof(VisibleMarkers));
    }

    partial void OnSelectedViewProviderChanged(PortViewProvider value)
    {
        SaveCoordinatesCommand.NotifyCanExecuteChanged();
        ClearCoordinatesCommand.NotifyCanExecuteChanged();
    }

    partial void OnPendingCoordinatesChanged(double[]? value)
    {
        OnPropertyChanged(nameof(HasPendingCoordinates));
        OnPropertyChanged(nameof(MapMarkers));
        SaveCoordinatesCommand.NotifyCanExecuteChanged();
    }

    partial void OnPendingSchematicPointChanged(SchemePointSelection? value)
    {
        OnPropertyChanged(nameof(VisibleMarkers));
        SaveCoordinatesCommand.NotifyCanExecuteChanged();
    }

    partial void OnSelectedPageIndexChanged(int value)
    {
        OnPropertyChanged(nameof(PageDisplay));
        OnPropertyChanged(nameof(VisibleMarkers));
        PreviousPageCommand.NotifyCanExecuteChanged();
        NextPageCommand.NotifyCanExecuteChanged();
    }

    partial void OnPageCountChanged(int value)
    {
        OnPropertyChanged(nameof(PageDisplay));
        OnPropertyChanged(nameof(HasMultiplePages));
        if (SelectedPort is not null && GetCoordinates(SelectedPort).Schematic is { } coordinates && coordinates.PageIndex < value)
            SelectedPageIndex = coordinates.PageIndex;
        else if (SelectedPageIndex >= value)
            SelectedPageIndex = value - 1;
        PreviousPageCommand.NotifyCanExecuteChanged();
        NextPageCommand.NotifyCanExecuteChanged();
    }

    partial void OnPageWidthChanged(double value) => OnPropertyChanged(nameof(VisibleMarkers));
    partial void OnPageHeightChanged(double value) => OnPropertyChanged(nameof(VisibleMarkers));

    partial void OnIsBusyChanged(bool value)
    {
        RefreshCommand.NotifyCanExecuteChanged();
        LoadIfNeededCommand.NotifyCanExecuteChanged();
        SaveCoordinatesCommand.NotifyCanExecuteChanged();
        ClearCoordinatesCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanLoadIfNeeded))]
    private async Task LoadIfNeededAsync()
    {
        if (hasLoaded)
            return;

        await RefreshAsync();
    }

    private bool CanLoadIfNeeded() => !hasLoaded && !IsBusy;

    [RelayCommand(CanExecute = nameof(CanRefresh))]
    private async Task RefreshAsync()
    {
        IsBusy = true;
        ReportStatus("Загрузка портов и проверка сети…", Status.IsRunning);
        try
        {
            var request = new SteampowerGetVirtualPortsRequest();
            messenger.Send(request);
            if (!request.HasReceivedResponse)
                throw new InvalidOperationException($"Обработчик {request.GetType().Name} не зарегистрирован в шине сообщений.");

            var portList = (await request)?.ToList() ?? [];
            var items = portList.Select(port =>
            {
                var connectionDescription = port.Connect == ConnectFamily.Tcp || OperatingSystem.IsLinux()
                    ? $"{port.Connect} [{port.Alias}]"
                    : port.Connect.ToString();

                return new DeviceItemViewModel(new DeviceItem
                {
                    Unit = Unit.Port,
                    Id = port.Id,
                    Description = $"{port} {connectionDescription}",
                    Status = new ObjectStatus { Message = "Проверка доступности…" },
                    CoordinatesJson = port.CoordinatesJson,
                    NetAddress = port.NetAddress,
                    AvailableCounterCount = port.AvailableCounterCount,
                    UnavailableCounterCount = port.UnavailableCounterCount
                });
            }).ToArray();

            var selectedId = SelectedPort?.Id;
            Ports = new ObservableCollection<DeviceItemViewModel>(items.OrderBy(item => item.Description));
            SelectedPort = Ports.FirstOrDefault(port => port.Id == selectedId) ?? Ports.FirstOrDefault();
            hasLoaded = true;
            LoadIfNeededCommand.NotifyCanExecuteChanged();
            availabilityCheckId = Guid.NewGuid();
            availabilityChecksRemaining = items.Length;
            ReportStatus($"Портов: {items.Length}; с географическими координатами: {items.Count(item => GetCoordinates(item).Geographic is not null)}; проверка доступности выполняется асинхронно.", Status.IsRunning);
            foreach (var port in items)
                messenger.Send(new SteampowerCheckPortAvailabilityMessage(availabilityCheckId, port.Id, port.NetAddress));
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Не удалось загрузить список портов.");
            ReportStatus($"Ошибка загрузки портов: {exception.Message}", Status.Failed);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanRefresh() => !IsBusy;

    public void Receive(SteampowerPortAvailabilityChangedMessage message)
    {
        if (message.CheckId != availabilityCheckId)
            return;

        var port = Ports.FirstOrDefault(item => item.Id == message.PortId);
        if (port is null)
            return;

        port.Status = message.Status.ObjStatus;
        port.Message = message.Status.Message;
        OnPropertyChanged(nameof(MapMarkers));
        OnPropertyChanged(nameof(VisibleMarkers));

        availabilityChecksRemaining--;
        if (availabilityChecksRemaining == 0)
        {
            var availableCount = Ports.Count(item => item.IsOnline);
            var unavailableCount = Ports.Count - availableCount;
            ReportStatus(
                $"Проверка портов завершена: доступны {availableCount}, недоступны {unavailableCount}.",
                unavailableCount == 0 ? Status.Success : Status.Failed);
        }
    }

    public void ReportStatus(string message, Status status = Status.Unknown) =>
        messenger.Send(new ServiceStatusItemMessage(new ServiceStatusItem
        {
            ServiceStatus = status,
            Message = message,
            PollType = PollMode.None
        }));

    [RelayCommand]
    private async Task SelectPortAsync(int portId)
    {
        var port = Ports.FirstOrDefault(item => item.Id == portId);
        if (port is null)
            return;

        SelectedPort = port;
        await EnsureCountersLoadedAsync(port);
    }

    [RelayCommand]
    private async Task ToggleCounterPopupAsync(int portId)
    {
        var port = Ports.FirstOrDefault(item => item.Id == portId);
        if (port is null)
            return;

        var shouldOpen = !port.IsCountersPopupOpen;
        SelectedPort = port;
        foreach (var item in Ports)
            item.IsCountersPopupOpen = false;
        port.IsCountersPopupOpen = shouldOpen;
        if (shouldOpen)
            await EnsureCountersLoadedAsync(port);
    }

    private Task EnsureCountersLoadedAsync(DeviceItemViewModel port)
    {
        if (port.IsCountersLoaded)
            return Task.CompletedTask;
        if (counterLoads.TryGetValue(port.Id, out var existing))
            return existing.Task;

        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        counterLoads.Add(port.Id, completion);
        _ = LoadCountersAsync(port, completion);
        return completion.Task;
    }

    private async Task LoadCountersAsync(DeviceItemViewModel port, TaskCompletionSource completion)
    {
        port.CounterLoadMessage = "Загрузка счётчиков…";
        try
        {
            var request = new SteampowerGetPortCountersRequest(port.Id);
            messenger.Send(request);
            if (!request.HasReceivedResponse)
                throw new InvalidOperationException($"Обработчик {request.GetType().Name} не зарегистрирован в шине сообщений.");

            var counters = await request;
            foreach (var counter in counters)
            {
                port.Children.Add(new DeviceItemViewModel(new DeviceItem
                {
                    Unit = Unit.Point,
                    Id = counter.Id,
                    ParentId = port.Id,
                    Description = counter.DisplayName,
                    Status = new ObjectStatus
                    {
                        ObjStatus = counter.Active ? Status.Success : Status.Failed,
                        Message = counter.Active ? "Включён в конфигурации" : "Отключён в конфигурации"
                    }
                }));
            }

            port.IsCountersLoaded = true;
            port.CounterLoadMessage = counters.Count == 0 ? "Счётчики не найдены." : string.Empty;
            OnPropertyChanged(nameof(MapMarkers));
            OnPropertyChanged(nameof(VisibleMarkers));
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Не удалось загрузить счётчики порта {PortId}.", port.Id);
            port.CounterLoadMessage = $"Ошибка загрузки счётчиков: {exception.Message}";
            ReportStatus(port.CounterLoadMessage, Status.Failed);
        }
        finally
        {
            counterLoads.Remove(port.Id);
            completion.SetResult();
        }
    }

    [RelayCommand]
    private void SetPendingCoordinates(GeographicPointSelection point)
    {
        if (SelectedPort is null)
        {
            ReportStatus("Сначала выберите порт в списке слева.");
            return;
        }

        if (!double.IsFinite(point.Latitude) || !double.IsFinite(point.Longitude)
            || point.Latitude is < -90 or > 90 || point.Longitude is < -180 or > 180)
        {
            ReportStatus("Карта вернула некорректные координаты.", Status.Failed);
            return;
        }

        PendingCoordinates = [point.Latitude, point.Longitude];
        ReportStatus($"Выбрана позиция для порта «{SelectedPort.Description}». Сохраните привязку.");
    }

    [RelayCommand]
    private void PlaceMarker(SchemePointSelection point)
    {
        if (IsBusy)
            return;
        if (SelectedPort is null)
        {
            ReportStatus("Сначала выберите порт.");
            return;
        }
        if (point.PageIndex < 0 || point.PageIndex >= PageCount
            || !double.IsFinite(point.X) || !double.IsFinite(point.Y)
            || point.X is < 0 or > 1 || point.Y is < 0 or > 1)
        {
            ReportStatus("Не удалось определить положение на схеме.", Status.Failed);
            return;
        }

        PendingSchematicPoint = point;
        ReportStatus($"Положение для порта «{SelectedPort.Description}» задано. Сохраните привязку.");
    }

    private bool CanSaveCoordinates() => SelectedPort is not null && !IsBusy && SelectedViewProvider switch
    {
        PortViewProvider.Schematic => PendingSchematicPoint is not null,
        PortViewProvider.GeographicMap => PendingCoordinates is { Length: 2 },
        _ => false
    };

    [RelayCommand(CanExecute = nameof(CanSaveCoordinates))]
    private async Task SaveCoordinatesAsync()
    {
        if (SelectedPort is not { } selected)
            return;

        IsBusy = true;
        try
        {
            var coordinates = GetCoordinates(selected);
            if (SelectedViewProvider == PortViewProvider.Schematic)
            {
                if (PendingSchematicPoint is not { } pendingSchematic)
                    return;

                var schematicCoordinates = new SchematicPortCoordinatesDto
                {
                    PageIndex = pendingSchematic.PageIndex,
                    X = pendingSchematic.X,
                    Y = pendingSchematic.Y
                };
                coordinates.Schematic = schematicCoordinates;
                await SendCoordinateRequestAsync(new SteampowerPortCoordinatesRequest(
                    selected.Id, PortCoordinatesAction.SetSchematic, schematicCoordinates: schematicCoordinates));
            }
            else
            {
                if (PendingCoordinates is not { Length: 2 } pendingCoordinates)
                    return;

                coordinates.Geographic = pendingCoordinates;
                await SendCoordinateRequestAsync(new SteampowerPortCoordinatesRequest(
                    selected.Id,
                    PortCoordinatesAction.SetGeographic,
                    coordinatesJson: VirtualPortCoordinatesJson.Serialize(coordinates)));
            }

            UpdatePortCoordinates(selected, coordinates);
            WeakReferenceMessenger.Default.Send(new PortCoordinatesChangedMessage(selected.Id));
            ReportStatus($"Привязка порта «{selected.Description}» сохранена.", Status.Success);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Не удалось сохранить координаты порта {PortId}.", selected.Id);
            ReportStatus($"Ошибка сохранения привязки: {exception.Message}", Status.Failed);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanClearCoordinates() => SelectedPort is not null && !IsBusy
        && (SelectedViewProvider == PortViewProvider.Schematic
            ? GetCoordinates(SelectedPort).Schematic is not null
            : GetCoordinates(SelectedPort).Geographic is not null);

    [RelayCommand(CanExecute = nameof(CanClearCoordinates))]
    private async Task ClearCoordinatesAsync()
    {
        if (SelectedPort is not { } selected)
            return;

        var schematic = SelectedViewProvider == PortViewProvider.Schematic;
        IsBusy = true;
        try
        {
            if (schematic)
                await SendCoordinateRequestAsync(new SteampowerPortCoordinatesRequest(
                    selected.Id, PortCoordinatesAction.ClearSchematic));
            else
                await SendCoordinateRequestAsync(new SteampowerPortCoordinatesRequest(
                    selected.Id, PortCoordinatesAction.ClearGeographic));

            var coordinates = GetCoordinates(selected);
            if (schematic)
                coordinates.Schematic = null;
            else
                coordinates.Geographic = null;

            UpdatePortCoordinates(selected, coordinates);
            WeakReferenceMessenger.Default.Send(new PortCoordinatesChangedMessage(selected.Id));
            ReportStatus($"Привязка порта «{selected.Description}» удалена.", Status.Success);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Не удалось удалить координаты порта {PortId}.", selected.Id);
            ReportStatus($"Ошибка удаления привязки: {exception.Message}", Status.Failed);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void UpdatePortCoordinates(DeviceItemViewModel selected, VirtualPortCoordinatesDto coordinates)
    {
        var coordinatesJson = coordinates.Geographic is null && coordinates.Schematic is null
            ? null
            : VirtualPortCoordinatesJson.Serialize(coordinates);
        selected.CoordinatesJson = coordinatesJson;
        PendingCoordinates = null;
        PendingSchematicPoint = null;
        OnPropertyChanged(nameof(LocatedPorts));
        OnPropertyChanged(nameof(MapMarkers));
        OnPropertyChanged(nameof(VisibleMarkers));
        OnPropertyChanged(nameof(SelectedPortGeographicCoordinates));
        OnPropertyChanged(nameof(Ports));
    }

    private async Task SendCoordinateRequestAsync(SteampowerPortCoordinatesRequest request)
    {
        messenger.Send(request);
        if (!request.HasReceivedResponse)
            throw new InvalidOperationException($"Обработчик {request.GetType().Name} не зарегистрирован в шине сообщений.");
        if (!await request)
            throw new InvalidOperationException($"Операция {request.GetType().Name} завершилась без подтверждения.");
    }

    [RelayCommand(CanExecute = nameof(CanGoToPreviousPage))]
    private void PreviousPage() => SelectedPageIndex--;

    [RelayCommand(CanExecute = nameof(CanGoToNextPage))]
    private void NextPage() => SelectedPageIndex++;

    private bool CanGoToPreviousPage() => SelectedPageIndex > 0;
    private bool CanGoToNextPage() => SelectedPageIndex < PageCount - 1;

    public void SetPageSize(double width, double height)
    {
        if (!double.IsFinite(width) || !double.IsFinite(height) || width <= 0 || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(width), "PDF page dimensions must be finite and positive.");

        PageWidth = width;
        PageHeight = height;
    }

    public void SetPageCount(int count)
    {
        if (count <= 0)
            throw new ArgumentOutOfRangeException(nameof(count));
        PageCount = count;
    }

    private VirtualPortCoordinatesDto GetCoordinates(DeviceItemViewModel port)
    {
        try
        {
            return VirtualPortCoordinatesJson.Deserialize(port.CoordinatesJson);
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException)
        {
            logger.LogWarning(exception, "У порта {PortId} некорректный JSON координат.", port.Id);
            return new VirtualPortCoordinatesDto();
        }
    }
}

public sealed record MapMarker(
    int PortId,
    string Name,
    string Address,
    string Availability,
    bool IsOnline,
    double[] Coordinates,
    IReadOnlyList<CounterMarker> Counters,
    int AvailableCounterCount,
    int UnavailableCounterCount,
    bool IsPending = false);

public record CounterMarker(string Name, bool IsAvailable);

public record PortSchemeMarker(
    string Name,
    double X,
    double Y,
    bool IsPending,
    int PortId,
    Status Status,
    string Availability,
    IReadOnlyList<CounterMarker> Counters,
    int AvailableCounterCount,
    int UnavailableCounterCount)
{
    public string CounterAvailabilitySummary => $"Доступны: {AvailableCounterCount}; недоступны: {UnavailableCounterCount}";
    public string StatusText => IsPending
        ? Availability
        : Status switch
        {
            Status.Success => "Доступен",
            Status.TimedOut or Status.Failed or Status.NotFound => "Недоступен",
            _ => "Не определён"
        };
}

public record SchemePointSelection(int PageIndex, double X, double Y);

public record GeographicPointSelection(double Latitude, double Longitude);