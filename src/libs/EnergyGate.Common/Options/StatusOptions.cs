
using EnergyGate.Common.Enums;

namespace EnergyGate.Common.Options;

/// <summary>Состояние объекта опроса с уведомлением об изменениях.</summary>
public class StatusOptions
{
    public event EventHandler? StatusChanged;
    public Unit Unit { get; set; } = Unit.None;
    public int? Id { get; set; } = 0;
    public bool Status { get; set; } = false;
    public string? Message { get; set; }

    public StatusOptions() { }
    public StatusOptions(Unit pUnit, int pId)
    {
        Id = pId;
        Unit = pUnit;
        StatusChanged?.Invoke(this, new());
    }
    public StatusOptions(Unit pUnit,int pId, bool pStatus, string? pMessage = null)
    {
        Id = pId;
        Unit = pUnit;
        Status = pStatus;
        if (pMessage != null) { Message = pMessage; }
        StatusChanged?.Invoke(this, new());
    }
    public StatusOptions(bool pStatus, string? pMessage = null)
    {
        Status = pStatus;
        if (pMessage != null) { Message = pMessage; }
        StatusChanged?.Invoke(this, new());
    }
    public override string ToString() => $"Status:{Status} [{Message}]";
    public void SetStatus(bool pStatus, string? pMessage = null)
    {
        Status = pStatus;
        if (pMessage != null) { Message = pMessage; }
        StatusChanged?.Invoke(this, new());
    }
    public void AppendStatus(bool pStatus, string? pMessage = null)
    {
        Status = Status && pStatus;
        if (pMessage != null) { Message += " " + pMessage; }
        StatusChanged?.Invoke(this, new());
    }
}
