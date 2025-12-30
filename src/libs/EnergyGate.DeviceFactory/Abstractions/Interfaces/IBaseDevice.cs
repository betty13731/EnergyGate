namespace EnergyGate.DeviceFactory.Abstractions.Interfaces;
using EnergyGate.Common.Enums;

public interface IBaseDevice
{
    event EventHandler<DeviceStatusChangedEventArgs>? StatusChanged;
    Unit Unit { get;}
    int Id { get; }
    bool Status { get; }
    string? Message { get;}
    bool IsPoll { get; }
    void ChangeStatus(bool status,string? message);
}
public class DeviceStatusChangedEventArgs : EventArgs
{
    public int ParentId { get; set; }
}

