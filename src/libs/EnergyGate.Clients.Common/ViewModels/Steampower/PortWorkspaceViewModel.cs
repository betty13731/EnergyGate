using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using EnergyGate.Common.Abstractions;
using EnergyGate.Common.Enums;
using EnergyGate.Clients.Common.Messages.Steampower;
using EnergyGate.Clients.Common.Models;
using Microsoft.Extensions.Logging;

namespace EnergyGate.Clients.Common.ViewModels.Steampower;

/// <summary>Загружает порты, управляет выбором и лениво получает их счётчики.</summary>
public partial class PortWorkspaceViewModel : ObservableObject
{
    private readonly IMessenger messenger;
    private readonly ILogger<PortWorkspaceViewModel> logger;
    private readonly Dictionary<int, TaskCompletionSource> counterLoads = [];
    private bool lastRefreshSucceeded;
    private bool hasStartedAvailabilityCheck;
    private bool isRefreshing;
    private Guid availabilityCheckId;
    private int availabilityChecksRemaining;

    [ObservableProperty]
    private ObservableCollection<DeviceItemViewModel> ports = [];

    [ObservableProperty]
    private DeviceItemViewModel? selectedPort;

    public PortSchemeViewModel Scheme { get; }

    public PortWorkspaceViewModel(
        IMessenger messenger,
        ILogger<PortWorkspaceViewModel> logger,
        PortSchemeViewModel scheme)
    {
        this.messenger = messenger;
        this.logger = logger;
        Scheme = scheme;
        Scheme.SelectPortHandler = SelectPortAsync;
        Scheme.ToggleCounterPopupHandler = ToggleCounterPopupAsync;
        Scheme.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(PortSchemeViewModel.IsBusy))
                NotifyIsBusyChanged();
        };
        this.messenger.Register<SteampowerPortAvailabilityChangedMessage>(this, (_, message) => Receive(message));
    }

    public bool IsBusy => isRefreshing || Scheme.IsBusy;

    partial void OnPortsChanged(ObservableCollection<DeviceItemViewModel> value)
    {
        Scheme.Ports = value;
        Scheme.NotifyMarkersChanged();
    }

    partial void OnSelectedPortChanged(DeviceItemViewModel? value)
    {
        foreach (var port in Ports)
            port.IsCountersPopupOpen = false;
        Scheme.SelectedPort = value;
        Scheme.NotifyMarkersChanged();
    }

    private void NotifyIsBusyChanged()
    {
        OnPropertyChanged(nameof(IsBusy));
        RefreshCommand.NotifyCanExecuteChanged();
    }

    private void SetRefreshing(bool value)
    {
        if (isRefreshing == value)
            return;
        isRefreshing = value;
        NotifyIsBusyChanged();
    }

    [RelayCommand(CanExecute = nameof(CanRefresh))]
    private async Task RefreshAsync()
    {
        lastRefreshSucceeded = false;
        hasStartedAvailabilityCheck = false;
        SetRefreshing(true);
        ReportStatus("Загрузка портов…", Status.IsRunning);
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
                    Description = $"{port.Family} Id:{port.Id} {port.Name} {connectionDescription}",
                    Location = port.Location,
                    Status = new ObjectStatus { Message = "Проверка доступности…" },
                    CoordinatesJson = port.CoordinatesJson,
                    AvailableCounterCount = port.AvailableCounterCount,
                    UnavailableCounterCount = port.UnavailableCounterCount
                });
            }).ToArray();

            var selectedId = SelectedPort?.Id;
            Ports = new ObservableCollection<DeviceItemViewModel>(items.OrderBy(item => item.Description));
            SelectedPort = Ports.FirstOrDefault(port => port.Id == selectedId) ?? Ports.FirstOrDefault();
            lastRefreshSucceeded = true;
            if (items.Length == 0)
            {
                ReportStatus("Порты не найдены.", Status.Success);
                return;
            }

            ReportStatus($"Загружено портов: {items.Length}.", Status.Success);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Не удалось загрузить список портов.");
            ReportStatus($"Ошибка загрузки портов: {exception.Message}", Status.Failed);
        }
        finally
        {
            SetRefreshing(false);
        }
    }

    private bool CanRefresh() => !IsBusy;

    [RelayCommand]
    private void CheckAvailability()
    {
        if (!lastRefreshSucceeded || hasStartedAvailabilityCheck)
            return;

        hasStartedAvailabilityCheck = true;
        availabilityCheckId = Guid.NewGuid();
        availabilityChecksRemaining = Ports.Count;
        if (availabilityChecksRemaining == 0)
        {
            ReportStatus("Порты не найдены.", Status.Success);
            return;
        }

        ReportStatus($"Портов: {availabilityChecksRemaining}; проверка доступности выполняется асинхронно.", Status.IsRunning);
        _ = CheckPortAvailabilityAsync(availabilityCheckId);
    }

    private async Task CheckPortAvailabilityAsync(Guid checkId)
    {
        try
        {
            var request = new SteampowerCheckPortsAvailabilityRequest(checkId);
            messenger.Send(request);
            if (!request.HasReceivedResponse)
                throw new InvalidOperationException($"Обработчик {request.GetType().Name} не зарегистрирован в шине сообщений.");
            if (!await request)
                throw new InvalidOperationException("Проверка доступности портов завершилась без подтверждения.");
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Не удалось проверить доступность портов.");
            if (checkId == availabilityCheckId)
                ReportStatus($"Ошибка проверки доступности портов: {exception.Message}", Status.Failed);
        }
    }

    public void Receive(SteampowerPortAvailabilityChangedMessage message)
    {
        if (message.CheckId != availabilityCheckId)
            return;

        var port = Ports.FirstOrDefault(item => item.Id == message.PortId);
        if (port is null)
            return;

        port.Status = message.Status;
        Scheme.NotifyMarkersChanged();

        availabilityChecksRemaining--;
        if (availabilityChecksRemaining == 0)
        {
            var availableCount = Ports.Count(item => item.Status == Status.Success);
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
        Scheme.NotifyMarkersChanged();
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
            Scheme.NotifyMarkersChanged();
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

}
