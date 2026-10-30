using EnergyGate.DeviceFactory.Abstractions.Base;
using EnergyGate.Common.Enums;

namespace EnergyGate.DeviceFactory.Implementation.Command;
/// <summary>Задаёт команду чтения показаний счётчика Mercury 201.</summary>
public class Mercury201Commands : ModelCommands
{
    public Mercury201Commands() : 
        base(PointsFamily.Mercury201, [new(PointCommandType.CountsEnergy, [0x27], 23)]) { }
}
