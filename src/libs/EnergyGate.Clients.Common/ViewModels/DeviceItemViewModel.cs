using CommunityToolkit.Mvvm.ComponentModel;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Common.Abstractions;
using EnergyGate.Common.Enums;
using System.Collections.ObjectModel;

namespace EnergyGate.Clients.Common.ViewModels;

public partial class DeviceItemViewModel : ObservableObject
{
    public ObservableCollection<DeviceItemViewModel> Children { get; } = new();
    public Unit Unit { get; private set; }
    public int? Id { get; private set; }
    public int? ParentId { get; private set; }
    public string? Description { get; private set; }
    public DeviceItemViewModel? Parent { get; set; }
    
    [ObservableProperty]
    public partial ObjectStatus Status { get; set; }

    public DeviceItemViewModel(DeviceItem item)
    {
       Unit = item.Unit;
       Id = item.Id;
       ParentId = item.ParentId;
       Description = item.Description;
       Status = item.Status;
      
    }
    public override string ToString()
    {
        return $"{Description}";
    }
}

