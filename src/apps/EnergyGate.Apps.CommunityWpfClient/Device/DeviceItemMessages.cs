using CommunityToolkit.Mvvm.Messaging.Messages;
using EnergyGate.Common.ViewModels;

namespace EnergyGate.Apps.CommunityWpfClient.Entities.Device;

public record DeviceItemMessage(DeviceItem Item);
public record DevicesProcessingInitMessage(); 
public class DeviceItemsRequestMessage : AsyncRequestMessage<IEnumerable<DeviceItem>> { }
