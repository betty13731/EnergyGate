using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.DeviceFactory.Abstractions.Base;
using EnergyGate.Core.BusinessLogic.Abstractions;

namespace EnergyGate.DeviceFactory.Implementation.Port;

public class VirtualDevice : VirtualPortDevice
{
    public VirtualDevice(VirtualPortDto virtualPortDTO, IPointDataService pointDataService) : 
        base(virtualPortDTO, pointDataService) { }
}
