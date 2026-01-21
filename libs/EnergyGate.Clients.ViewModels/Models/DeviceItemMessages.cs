using CommunityToolkit.Mvvm.Messaging.Messages;

namespace EnergyGate.Clients.Models;

public record DeviceItemMessage(DeviceItem Item);
public record DevicesProcessingInitMessage(); 
public class DeviceItemsRequestMessage : AsyncRequestMessage<IEnumerable<DeviceItem>> { }
