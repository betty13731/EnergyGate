using EnergyGate.Clients.Common.Models.Steampower;
using EnergyGate.Common.Enums;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class PortAvailabilityClassifierTests
{
    [TestMethod]
    public void ClassifyMapsStatusesToAvailabilityStates()
    {
        Assert.AreEqual(PortAvailabilityState.Available, PortAvailabilityClassifier.Classify(Status.Success));
        Assert.AreEqual(PortAvailabilityState.Unavailable, PortAvailabilityClassifier.Classify(Status.TimedOut));
        Assert.AreEqual(PortAvailabilityState.Unavailable, PortAvailabilityClassifier.Classify(Status.Failed));
        Assert.AreEqual(PortAvailabilityState.Unavailable, PortAvailabilityClassifier.Classify(Status.NotFound));
        Assert.AreEqual(PortAvailabilityState.Unknown, PortAvailabilityClassifier.Classify(Status.Unknown));
        Assert.AreEqual(PortAvailabilityState.Unknown, PortAvailabilityClassifier.Classify(Status.IsPolling));
    }
}
