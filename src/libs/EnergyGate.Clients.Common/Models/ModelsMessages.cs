using CommunityToolkit.Mvvm.Messaging.Messages;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
namespace EnergyGate.Clients.Common.Models;

public record DeviceItemMessage(DeviceItem Item);
//public record DevicesProcessingInitMessage(PollMode Item); 
public class DeviceItemsRequestMessage : AsyncRequestMessage<IEnumerable<DeviceItem>> { }
public class DatabaseAvailabilityRequestMessage : AsyncRequestMessage<bool> { }
public record DatabaseAvailabilityChangedMessage(DatabaseAvailabilityDto Item);
public record ServiceStatusItemMessage(ServiceStatusItem Item);
public record ChangePollModeMessage(PollMode Item);
public record ForceLoadPortsMessage;

