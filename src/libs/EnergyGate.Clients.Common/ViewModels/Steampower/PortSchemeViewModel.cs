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
using Microsoft.Extensions.Logging;

namespace EnergyGate.Clients.Common.ViewModels.Steampower;

/// <summary>Управляет отображением одностраничной PDF-схемы и привязками портов.</summary>
public partial class PortSchemeViewModel : ObservableObject
{
    private readonly IMessenger messenger;
    private readonly ILogger<PortSchemeViewModel> logger;

    [ObservableProperty]
    private ObservableCollection<DeviceItemViewModel> ports = [];

    [ObservableProperty]
    private DeviceItemViewModel? selectedPort;

    [ObservableProperty]
    private SchemePointSelection? pendingSchematicPoint;

    [ObservableProperty]
    private double pageWidth = 1;

    [ObservableProperty]
    private double pageHeight = 1;

    [ObservableProperty]
    private bool isBusy;

    internal Func<int, Task>? SelectPortHandler { get; set; }
    internal Func<int, Task>? ToggleCounterPopupHandler { get; set; }

    public PortSchemeViewModel(IMessenger messenger, ILogger<PortSchemeViewModel> logger)
    {
        this.messenger = messenger;
        this.logger = logger;
    }

    public IReadOnlyList<PortSchemeMarker> VisibleMarkers
    {
        get
        {
            var markers = Ports
                .Select(port => (Port: port, Coordinates: GetCoordinates(port)))
                .Where(item => item.Coordinates.Schematic is not null)
                .Select(item => new PortSchemeMarker(item.Port.Description ?? string.Empty,
                    item.Coordinates.Schematic!.X * PageWidth,
                    item.Coordinates.Schematic.Y * PageHeight,
                    false,
                    item.Port.Id,
                    item.Port.Status,
                    item.Port.Children.Select(counter => new CounterMarker(counter.Description ?? string.Empty,
                        counter.Status == Status.Success)).ToArray(),
                    item.Port.AvailableCounterCount,
                    item.Port.UnavailableCounterCount,
                    item.Port.IsCountersPopupOpen,
                    item.Port.Location ?? string.Empty))
                .ToList();

            if (PendingSchematicPoint is { } pending)
                markers.Add(new PortSchemeMarker(SelectedPort?.Description ?? "Новая позиция",
                    pending.X * PageWidth, pending.Y * PageHeight, true, SelectedPort?.Id ?? 0,
                    Status.Unknown, [], 0, 0));

            return markers;
        }
    }

    partial void OnPortsChanged(ObservableCollection<DeviceItemViewModel> value) => NotifyMarkersChanged();

    partial void OnSelectedPortChanged(DeviceItemViewModel? value)
    {
        PendingSchematicPoint = null;
        SaveCoordinatesCommand.NotifyCanExecuteChanged();
        ClearCoordinatesCommand.NotifyCanExecuteChanged();
        NotifyMarkersChanged();
    }

    partial void OnPendingSchematicPointChanged(SchemePointSelection? value)
    {
        NotifyMarkersChanged();
        SaveCoordinatesCommand.NotifyCanExecuteChanged();
    }

    partial void OnPageWidthChanged(double value) => NotifyMarkersChanged();
    partial void OnPageHeightChanged(double value) => NotifyMarkersChanged();

    partial void OnIsBusyChanged(bool value)
    {
        SaveCoordinatesCommand.NotifyCanExecuteChanged();
        ClearCoordinatesCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private async Task SelectPortAsync(int portId)
    {
        var handler = SelectPortHandler
            ?? throw new InvalidOperationException("Port scheme is not connected to its workspace.");
        await handler(portId);
    }

    [RelayCommand]
    private async Task ToggleCounterPopupAsync(int portId)
    {
        var handler = ToggleCounterPopupHandler
            ?? throw new InvalidOperationException("Port scheme is not connected to its workspace.");
        await handler(portId);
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
        if (!double.IsFinite(point.X) || !double.IsFinite(point.Y)
            || point.X is < 0 or > 1 || point.Y is < 0 or > 1)
        {
            ReportStatus("Не удалось определить положение на схеме.", Status.Failed);
            return;
        }

        PendingSchematicPoint = point;
        ReportStatus($"Положение для порта «{SelectedPort.Description}» задано. Сохраните привязку.");
    }

    private bool CanSaveCoordinates() => SelectedPort is not null && !IsBusy && PendingSchematicPoint is not null;

    [RelayCommand(CanExecute = nameof(CanSaveCoordinates))]
    private async Task SaveCoordinatesAsync()
    {
        if (SelectedPort is not { } selected)
            return;

        IsBusy = true;
        try
        {
            if (PendingSchematicPoint is not { } pendingSchematic)
                return;

            var coordinates = new SchematicPortCoordinatesDto
            {
                X = pendingSchematic.X,
                Y = pendingSchematic.Y
            };
            await SendCoordinateRequestAsync(new SteampowerPortCoordinatesRequest(
                selected.Id, PortCoordinatesAction.SetSchematic, schematicCoordinates: coordinates));

            UpdatePortCoordinates(selected, new VirtualPortCoordinatesDto { Schematic = coordinates });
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
        && GetCoordinates(SelectedPort).Schematic is not null;

    [RelayCommand(CanExecute = nameof(CanClearCoordinates))]
    private async Task ClearCoordinatesAsync()
    {
        if (SelectedPort is not { } selected)
            return;

        IsBusy = true;
        try
        {
            await SendCoordinateRequestAsync(new SteampowerPortCoordinatesRequest(
                selected.Id, PortCoordinatesAction.ClearSchematic));

            UpdatePortCoordinates(selected, new VirtualPortCoordinatesDto());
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
        selected.CoordinatesJson = coordinates.Schematic is null
            ? null
            : VirtualPortCoordinatesJson.Serialize(coordinates);
        PendingSchematicPoint = null;
        NotifyMarkersChanged();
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

    public void SetPageSize(double width, double height)
    {
        if (!double.IsFinite(width) || !double.IsFinite(height) || width <= 0 || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(width), "PDF page dimensions must be finite and positive.");

        PageWidth = width;
        PageHeight = height;
    }

    internal void NotifyMarkersChanged() => OnPropertyChanged(nameof(VisibleMarkers));

    public void ReportStatus(string message, Status status = Status.Unknown) =>
        messenger.Send(new ServiceStatusItemMessage(new ServiceStatusItem
        {
            ServiceStatus = status,
            Message = message,
            PollType = PollMode.None
        }));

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

public record CounterMarker(string Name, bool IsAvailable);

public record PortSchemeMarker(
    string Description,
    double X,
    double Y,
    bool IsPending,
    int PortId,
    Status Status,
    IReadOnlyList<CounterMarker> Counters,
    int AvailableCounterCount,
    int UnavailableCounterCount,
    bool IsCountersPopupOpen = false,
    string Location = "")
{
    public string CounterAvailabilitySummary => $"Доступны: {AvailableCounterCount}; недоступны: {UnavailableCounterCount}";
}

public record SchemePointSelection(double X, double Y);
