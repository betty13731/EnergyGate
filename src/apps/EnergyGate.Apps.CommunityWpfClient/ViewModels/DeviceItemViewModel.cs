using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging.Messages;
using EnergyGate.Common.Enums;
using EnergyGate.Common.Options;
using EnergyGate.Apps.CommunityWpfClient.Entities.Device;

namespace EnergyGate.Common.ViewModels;

public class DeviceItemViewModel : ObservableObject
{
    public Unit Device { get; set; }
    public int? Id { get; set; }
    public StatusOptions StatusOptions { get; set; }

    public DeviceItemViewModel(DeviceItem item)
    {
        Device = item.Device;
        Id = item.Id;
        StatusOptions = item.StatusOptions;
    }
}

