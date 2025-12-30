using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.DeviceFactory.Abstractions.Base;

namespace EnergyGate.DeviceFactory.Implementation.Port;

public class ComPortDevice : VirtualPortDevice 
{
    public ComPortDevice(VirtualPortDto virtualPortDTO, IPointDataService pointDataService) : 
        base(virtualPortDTO, pointDataService) { }
}