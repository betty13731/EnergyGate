using CommunityToolkit.Mvvm.ComponentModel;
using EnergyGate.Clients.Common.Models;

using EnergyGate.Common.Enums;
using System.Collections.ObjectModel;

namespace EnergyGate.Clients.Common.ViewModels;

/// <summary>Представляет устройство опроса и его состояние в клиентском дереве.</summary>
public partial class DeviceItemViewModel(DeviceItem item) : ObservableObject
{
    public ObservableCollection<DeviceItemViewModel> Children { get; } = [];
    public Unit Unit { get; private set; } = item.Unit;
    public int? Id { get; private set; } = item.Id;
    public DeviceItemViewModel? Parent { get; set; }
    public string? Description { get; private set; } = item.Description;
    [ObservableProperty]
    public partial Status Status { get; set; } = item.Status.ObjStatus;

    public string? Message { get; set; } = item.Status.Message;
    [ObservableProperty]
    public partial string? FullMessage { get; set; } = item.Status.Message;
    [ObservableProperty]
    public partial bool IsExpanded { get; set; } = false;
    [ObservableProperty] 
    public partial bool HasChildren { get; set; } = item.Unit is Unit.Port;
    [ObservableProperty]
    public partial bool IsSelected { get; set; } = false;
    public override string ToString()
    {
        return $"{Description}";
    }
}

