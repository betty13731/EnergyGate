using CommunityToolkit.Mvvm.ComponentModel;
using EnergyGate.Clients.Models;
using EnergyGate.Common.Enums;

namespace EnergyGate.Clients.ViewModels;

public partial class DeviceItemViewModel : ObservableObject
{
    public Unit Unit { get; set; }
    public int Id { get; set; }
    public string Description { get; set; }

    [ObservableProperty]
    private bool status;
    
    [ObservableProperty]
    private string? message;
    
    [ObservableProperty]
    private string? processMessage;

    public DeviceItemViewModel(DeviceItem item)
    {
       Unit = item.Unit;
       Id = item.Id;
       Description = item.Description;
       Status = item.Status;
       Message = item.Message;
    }
}

