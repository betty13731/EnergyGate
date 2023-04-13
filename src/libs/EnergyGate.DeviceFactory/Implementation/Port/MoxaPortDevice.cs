using Microsoft.Extensions.Logging;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.DeviceFactory.Abstractions.Base;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;

namespace EnergyGate.DeviceFactory.Implementation.Port;

public class MoxaPortDevice : VirtualPortDevice 
{
    public MoxaPortDevice(VirtualPortDto virtualPortDTO, IPointDataService pointDataService) : 
        base(virtualPortDTO, pointDataService) { }
}