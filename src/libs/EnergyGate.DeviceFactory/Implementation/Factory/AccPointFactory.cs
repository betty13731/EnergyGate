using EnergyGate.DeviceFactory.Implementation.Point;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;

namespace EnergyGate.DeviceFactory.Implementation.Factory;

public class AccPointFactory
{
    private readonly PCommandFactory? _commandFactory;
    public AccPointFactory(PCommandFactory? commandFactory)
    {
        _commandFactory = commandFactory;
    }

    public IAccPointDevice? GetPointDevice(AccPointDto? pointDTO)
    { 
        IAccPointDevice? point = pointDTO?.DevTypeId switch
        {
            1 => new SetPschDevice(pointDTO),
            2 => new SetPschDevice(pointDTO),
            3 => new Mercury201Device(pointDTO),
            4 => new Mercury234Device(pointDTO),
            5 => new Mercury230Device(pointDTO),
            6 => new Mercury230Device(pointDTO),
            7 => new Mercury234Device(pointDTO),
            8 => new Mercury234Device(pointDTO),
            _ => null,
        };
        var commands = _commandFactory?.Resolve(point.Family);
        point?.AddCommands(commands);
        return point;
    }
}
