using CommunityToolkit.Mvvm.Messaging.Messages;

namespace EnergyGate.Apps.CommunityWpfClient.Entities.Device;

public record DeviceItemMessage(DeviceItem Item);

public class DeviceItemsRequestMessage : AsyncRequestMessage<IEnumerable<DeviceItem>> { }