using EnergyGate.Common.Enums; 
namespace EnergyGate.Common.Options;
public class StatusOptions
{
    public bool Status { get; set; } = false;
    public string? Message { get; set; }
    public StatusOptions() { }
    public StatusOptions(bool pStatus, string? pMessage = null)
    {
        Status = pStatus;
        if (pMessage != null) { Message = pMessage; }
    }
    public override string ToString() => $"Status:{Status} [{Message}]";
    public void SetStatus(bool pStatus, string? pMessage = null)
    {
        Status = pStatus;
        if (pMessage != null) { Message = pMessage; }
    }
    public void AppendStatus(bool pStatus, string? pMessage = null)
    {
        Status = Status && pStatus;
        if (pMessage != null) { Message += " " + pMessage; }
    }
}
