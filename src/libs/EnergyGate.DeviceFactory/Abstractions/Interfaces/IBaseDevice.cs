namespace EnergyGate.DeviceFactory.Abstractions.Interfaces;
using EnergyGate.Common.Enums;
using EnergyGate.Common.Abstractions;

public interface IBaseDevice
{
    event EventHandler<DeviceStatusChangedEventArgs>? StatusChanged;
    Unit Unit { get;}
    int Id { get; }
    ObjectStatus UnitStatus { get; }
    
    Status IsPoll { get; }
    void ChangeStatus(ObjectStatus? ppStatus);
    void ChangeStatus(Status? pStatus, string? pMessage);
    Status GetStatus();
    string ToString();
}
public class DeviceStatusChangedEventArgs : EventArgs
{
    public int ParentId { get; set; }
}


