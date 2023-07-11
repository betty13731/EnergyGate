using EnergyGate.Common.Enums;
using EnergyGate.Common.Options;

namespace EnergyGate.Apps.CommunityWpfClient.Entities.Device;
public class DeviceItem
{
    public Unit Device { get; set; }
    public int? Id { get; set; }
    public StatusOptions StatusOptions { get; set; }
}