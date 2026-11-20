using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Common.Enums;
using Microsoft.Extensions.Logging;
using System.Collections.ObjectModel;

namespace EnergyGate.Clients.Common.ViewModels;
public partial class AMRViewModel : ViewModelBase, IRecipient<DeviceItemMessage>, IRecipient<ServiceStatusItemMessage>
{
    public Type? EnumPollType => typeof(PollMode);
    public IReadOnlyList<PollMode> PollModes { get; } = Enum.GetValues<PollMode>();
    private PollMode _pollType = PollMode.None;
    public PollMode PollType
    {
        get => _pollType;
        set
        {
            if (_pollType != value)
            {
                _pollType = value;
                _messenger.Send(new ChangePollModeMessage(value));
                OnPropertyChanged(nameof(PollType));
 
            }
        }
    }
    public bool IsPolling => PollType != PollMode.None;
    private readonly ObservableCollection<DeviceItemViewModel> _deviceItems = [];   
    public ObservableCollection<DeviceItemViewModel> DeviceItems => _deviceItems;
    
    private readonly IMessenger _messenger;
    private readonly Action<Action> _dispatchToUi;
    private readonly SemaphoreSlim _loadGate = new(1, 1);
    private readonly ILogger<AMRViewModel> _logger;
    private bool _hasCheckedDatabaseAvailability;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CheckDatabaseAvailabilityCommand))]
    private bool isCheckingDatabaseAvailability;

    [ObservableProperty]
    private IReadOnlyList<DatabaseAvailabilityDto> databaseAvailability = [];

    [ObservableProperty]
    private string databaseAvailabilityMessage = "Проверка доступности основной базы данных не выполнялась.";

    public AMRViewModel(
        Action<Action> dispatchToUi,
        ILogger<AMRViewModel> logger)
    {
        ArgumentNullException.ThrowIfNull(dispatchToUi);
        _dispatchToUi = dispatchToUi;
        _logger = logger;
        _messenger = WeakReferenceMessenger.Default;
        _messenger.RegisterAll(this);
    }

    [RelayCommand(CanExecute = nameof(CanCheckDatabaseAvailability))]
    private async Task CheckDatabaseAvailabilityAsync()
    {
        IsCheckingDatabaseAvailability = true;
        DatabaseAvailabilityMessage = "Проверка доступности сети и подключения к основной базе данных...";

        try
        {
            var request = new DatabaseAvailabilityRequestMessage();
            _messenger.Send(request);
            if (!request.HasReceivedResponse)
                throw new InvalidOperationException("Обработчик проверки доступности базы данных не зарегистрирован.");

            var availability = await request;
            _dispatchToUi(() =>
            {
                DatabaseAvailability = [availability];
                DatabaseAvailabilityMessage = $"{availability.NetworkStatusText}; {availability.ConnectionStatusText}";
            });
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Не удалось проверить доступность основной базы данных.");
            _dispatchToUi(() =>
            {
                DatabaseAvailability = [];
                DatabaseAvailabilityMessage = $"Ошибка проверки основной базы данных: {exception.Message}";
            });
        }
        finally
        {
            _dispatchToUi(() => IsCheckingDatabaseAvailability = false);
        }
    }

    private bool CanCheckDatabaseAvailability() => !IsCheckingDatabaseAvailability;

    public void Receive(ServiceStatusItemMessage message)
    {
        if (message.Item.ServiceStatus != Status.Initialized) return;
        _dispatchToUi(() =>
        {
            PollType = message.Item.PollType;
            _ = LoadDeviceItemsAsync();
            if (!_hasCheckedDatabaseAvailability)
            {
                _hasCheckedDatabaseAvailability = true;
                CheckDatabaseAvailabilityCommand.Execute(null);
            }
        });
    }

    private async Task LoadDeviceItemsAsync()
    {
        await _loadGate.WaitAsync();
        try
        {
            if (_deviceItems.Any()) return;

            var result = await _messenger.Send<DeviceItemsRequestMessage>();
            foreach (var item in result)
            {
                switch (item.Unit)
                {
                    case Unit.Port:
                        if (!_deviceItems.Any(e => e.Id.Equals(item.Id)))
                            _deviceItems.Add(new DeviceItemViewModel(item));
                        break;
                    case Unit.Point:
                        var element = _deviceItems.FirstOrDefault(e => e.Id.Equals(item.ParentId));
                        if (element is not null && !element.Children.Any(e => e.Id.Equals(item.Id)))
                            element.Children.Add(new DeviceItemViewModel(item));
                        break;
                }
            }
        }
        catch (Exception)
        {
            // The service can still be initializing; the Initialized notification retries the request.
        }
        finally
        {
            OnPropertyChanged("AMRContext.DeviceItems");
            _loadGate.Release();
        }
    }
    public void Receive(DeviceItemMessage message)
    {
        _dispatchToUi(() => RefreshDeviceItem(message.Item));
    }
    /// <summary>
    /// Gets the current value of the counter.
    /// </summary>
    private void RefreshDeviceItem(DeviceItem? item)
    {
        try
        {
            var port = _deviceItems.FirstOrDefault(e => e.Id.Equals(item?.Unit is Unit.Port ? item.Id : item?.ParentId));            
            var now = DateTime.Now;
            if (item?.Unit is Unit.Point)
            {
                var unit = port?.Children?.FirstOrDefault(e => e.Id.Equals(item.Id));

                unit?.Status = item?.Status.ObjStatus ?? Status.Unknown;
                unit?.FullMessage = $"{now}: {item?.Status.Message}";

                port?.FullMessage = $"{port.Message}: {unit.Description}: {now} {item?.Status.Message}";
                if (port.IsExpanded)
                {
               //     OnPropertyChanged(nameof(DeviceItemViewModel.Status));
                //    OnPropertyChanged(nameof(DeviceItemViewModel.Message));
                }
            }
            else
            {
                port?.Status = item?.Status.ObjStatus ?? Status.Unknown;
                port?.Message = item?.Status.Message;
                port?.FullMessage = port.Message;
            }
          
        }
        
        catch (AggregateException ex)
        {
            Console.WriteLine(ex.Message);
        }

        catch (Exception ex) 
        {
            Console.WriteLine(ex.Message);
        }     
    }
}


