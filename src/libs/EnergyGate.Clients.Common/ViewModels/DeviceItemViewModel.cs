using CommunityToolkit.Mvvm.ComponentModel;
using EnergyGate.Common.Abstractions;
using EnergyGate.Clients.Common.Models;

using EnergyGate.Common.Enums;
using System.Collections.ObjectModel;

namespace EnergyGate.Clients.Common.ViewModels;

/// <summary>Представляет порт или счётчик в клиентском дереве вместе с его состоянием.</summary>
public partial class DeviceItemViewModel(DeviceItem item) : ObservableObject
{
    private readonly ObjectStatus objectStatus = item.Status;

    public ObservableCollection<DeviceItemViewModel> Children { get; } = [];
    public Unit Unit { get; private set; } = item.Unit;
    public int Id { get; private set; } = item.Id;
    public DeviceItemViewModel? Parent { get; set; }
    [ObservableProperty]
    public partial string? CoordinatesJson { get; set; } = item.CoordinatesJson;
    public string? Description { get; private set; } = item.Description;
    public string NetAddress { get; } = item.NetAddress;
    public bool IsOnline => Status == Status.Success;

    public Status Status
    {
        get => objectStatus.ObjStatus;
        set
        {
            if (objectStatus.ObjStatus == value) return;
            objectStatus.ObjStatus = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsOnline));
        }
    }

    public string? Message
    {
        get => objectStatus.Message;
        set
        {
            if (objectStatus.Message == value) return;
            objectStatus.Message = value;
            OnPropertyChanged();
        }
    }

    [ObservableProperty]
    public partial string? FullMessage { get; set; } = item.Status.Message;
    [ObservableProperty]
    public partial bool IsExpanded { get; set; } = false;
    [ObservableProperty] 
    public partial bool HasChildren { get; set; } = item.Unit is Unit.Port;
    [ObservableProperty]
    public partial bool IsSelected { get; set; } = false;
    [ObservableProperty]
    public partial bool IsCountersPopupOpen { get; set; }
    [ObservableProperty]
    public partial bool IsCountersLoaded { get; set; }
    [ObservableProperty]
    public partial string CounterLoadMessage { get; set; } = string.Empty;
    public int AvailableCounterCount => IsCountersLoaded
        ? Children.Count(counter => counter.Status == Status.Success)
        : item.AvailableCounterCount;
    public int UnavailableCounterCount => IsCountersLoaded
        ? Children.Count(counter => counter.Status != Status.Success)
        : item.UnavailableCounterCount;
    public string CounterAvailabilitySummary => $"Доступны: {AvailableCounterCount}; недоступны: {UnavailableCounterCount}";

    partial void OnIsCountersLoadedChanged(bool value)
    {
        OnPropertyChanged(nameof(AvailableCounterCount));
        OnPropertyChanged(nameof(UnavailableCounterCount));
        OnPropertyChanged(nameof(CounterAvailabilitySummary));
    }

    public override string ToString()
    {
        return $"{Description}";
    }
}

