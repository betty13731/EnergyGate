using EnergyGate.Common.Enums;
namespace EnergyGate.Clients.Common.Models;
public class ServiceStatusItem
{
    public Status ServiceStatus { get; set; }
    public string Message { get; set; }
    public PollMode PollType { get; set; }
    public bool CanForceLoadPorts { get; set; }
    public bool CanChangePollMode { get; set; }
}



