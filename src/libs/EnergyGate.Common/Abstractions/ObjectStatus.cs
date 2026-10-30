namespace EnergyGate.Common.Abstractions;
using EnergyGate.Common.Enums;

/// <summary>Сочетает код состояния объекта и поясняющее сообщение.</summary>
public record ObjectStatus
{
    public Status ObjStatus { get; set; } = Status.Unknown;
    public string? Message { get; set; }
    public void Change(Status? pStatus, string? pMessage)
    {
        ObjStatus = pStatus ?? ObjStatus;
        Message = pMessage ?? Message;
    }
    public void Change(ObjectStatus? ppStatus)
    {
        if (ppStatus is null) return;
        Change(ppStatus.ObjStatus, ppStatus.Message);
    }
    public override string ToString() => $"{ObjStatus} {Message}";
}