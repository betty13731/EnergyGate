using EnergyGate.DeviceFactory.Abstractions.Base;
using EnergyGate.Common.Enums;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;

namespace EnergyGate.DeviceFactory.Implementation.Command;
public class Mercury201Commands : ModelCommands
{
    public Mercury201Commands() : 
        base(PointsFamily.Mercury201, new PointCommandContext[] 
        {
            new PointCommandContext(PointCommandType.CountsEnergy, new byte[] { 0x27 }, 23)
        }) { }
}
