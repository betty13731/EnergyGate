using EnergyGate.Common.Enums;

namespace EnergyGate.Clients.Common.Models.Steampower;

public enum PortAvailabilityState
{
    Unknown,
    Available,
    Unavailable
}

public static class PortAvailabilityClassifier
{
    public static PortAvailabilityState Classify(Status status) => status switch
    {
        Status.Success => PortAvailabilityState.Available,
        Status.TimedOut or Status.Failed or Status.NotFound => PortAvailabilityState.Unavailable,
        _ => PortAvailabilityState.Unknown
    };
}
