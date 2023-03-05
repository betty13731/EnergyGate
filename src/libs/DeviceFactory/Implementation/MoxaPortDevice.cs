using EnergyGate.DeviceFactory.Model;
using EnergyGate.DeviceFactory.Abstractions;
using Microsoft.Extensions.Logging;
using EnergyGate.Domen;
namespace EnergyGate.DeviceFactory.Implementation;

public class MoxaPortDevice:VirtualPortDevice
{
    public MoxaPortDevice(VirtualPort virtualPortDTO, ILogger<IBaseDevice> logger) : base(virtualPortDTO, logger)
    {
        
    }
}  
