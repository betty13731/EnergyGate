using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.DeviceFactory.Abstractions.Base;

namespace EnergyGate.DeviceFactory.Implementation.Port;

public class MoxaPortDevice : VirtualPortDevice 
{
    public MoxaPortDevice(VirtualPortDto virtualPortDTO, IPointDataService pointDataService) : 
        base(virtualPortDTO, pointDataService) { }
}