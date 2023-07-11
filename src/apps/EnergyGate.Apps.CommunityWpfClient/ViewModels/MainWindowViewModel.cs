using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;

using EnergyGate.Apps.CommunityWpfClient.Entities.Device;
using EnergyGate.Common.ViewModels;

using Microsoft.Extensions.Hosting;

namespace EnergyGate.Apps.CommunityWpfClient.ViewModels;

public partial class MainWindowViewModel : IRecipient<DeviceItemMessage>
{
    //[ObservableProperty]
    //[NotifyCanExecuteChangedFor(nameof(IncrementCountCommand))]
    public ObservableCollection<DeviceItemViewModel> DeviceItems { get; } =  new();
    private readonly IMessenger _messenger;
    public MainWindowViewModel(IMessenger messenger)
    {
        _messenger = messenger;
        _messenger.RegisterAll(this);
       InitDevicesCommand = new AsyncRelayCommand(InitDevicesAsync);
    }
    public IAsyncRelayCommand InitDevicesCommand { get; }
    private async Task InitDevicesAsync()
    {
        try
        {
            DeviceItems.Clear();
            var result = await _messenger.Send<DeviceItemsRequestMessage>();
            foreach (var item in result)
            {
                AddDeviceItem(item);
            }
        }
        catch (Exception ex)
        {
            // Whoops!
        }
    }
    public void Receive(DeviceItemMessage message)
    {
        RefreshDeviceItem(message.Item);
    }
    private void AddDeviceItem(DeviceItem item)
    {
        DeviceItems.Add(new DeviceItemViewModel(item));
    }
    private void RefreshDeviceItem(DeviceItem item)
    {
        if (DeviceItems.Where(e => e.Device.Equals(item.Device) && e.Id.Equals(item.Id)).Any())
        {
            DeviceItems.Where(e => e.Device.Equals(item.Device) && e.Id.Equals(item.Id)).FirstOrDefault().StatusOptions = item.StatusOptions;
        }
        else DeviceItems.Add(new DeviceItemViewModel(item)); 
    }
}