using CommunityToolkit.Mvvm.ComponentModel;

using EnergyGate.Common.Enums;

namespace EnergyGate.Common.ViewModels;
public class DeviceItem
{
    public Unit Unit { get; set; }
    public int Id { get; set; }
    public int ParentId { get; set; }
    public string Description { get; set; }
    public bool Status { get; set; }
    public string? Message { get; set;}
}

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

