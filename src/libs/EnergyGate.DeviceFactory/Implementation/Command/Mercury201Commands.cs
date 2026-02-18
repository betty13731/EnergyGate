using EnergyGate.DeviceFactory.Abstractions.Base;
using EnergyGate.Common.Enums;

namespace EnergyGate.DeviceFactory.Implementation.Command;
public class Mercury201Commands : ModelCommands
{
    public Mercury201Commands() : 
        base(PointsFamily.Mercury201, [new(PointCommandType.CountsEnergy, [0x27], 23)]) { }
}
