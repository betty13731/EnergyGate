using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.DeviceFactory.Abstractions.Base;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;

namespace EnergyGate.DeviceFactory.Implementation.Port;

/// <summary>Представляет виртуальный порт с подключёнными приборами учёта.</summary>
public class VirtualDevice(VirtualPortDto portDto, IVirtualPortConnect portConnect, IPointDataService pointDataService) : VirtualPortDevice(portDto, portConnect, pointDataService)
{ }

