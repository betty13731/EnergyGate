using CommunityToolkit.Mvvm.Messaging.Messages;
using EnergyGate.Common.Enums;
namespace EnergyGate.Clients.Common.Models;

public record DeviceItemMessage(DeviceItem Item);
//public record DevicesProcessingInitMessage(PollMode Item); 
public class DeviceItemsRequestMessage : AsyncRequestMessage<IEnumerable<DeviceItem>> { }
public record ServiceStatusItemMessage(ServiceStatusItem Item);
public record ChangePollModeMessage(PollMode Item);

