using EnergyGate.DeviceFactory.Abstractions;
namespace EnergyGate.DeviceFactory.Implementation.Command;
public class Mercury201Commands : ModelCommands
{
    public Mercury201Commands() : 
        base(PointsFamily.Mercury201, new PCommandContext[] 
        {
            new PCommandContext(PCommandType.CountsEnergy, new byte[] { 0x27 }, 23)
        }) { }
}
