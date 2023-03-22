using EnergyGate.DeviceFactory.Abstractions;
using EnergyGate.DeviceFactory.Implementation.Point;
using EnergyGate.Domen;
using Microsoft.Extensions.Logging;

namespace EnergyGate.DeviceFactory.Implementation.Factory;

public class AccPointFactory
{
    private readonly PCommandFactory? _commandFactory;
    private readonly ILogger<IBaseDevice> _logger;
    public AccPointFactory(PCommandFactory? commandFactory, ILogger<IBaseDevice> logger)
    {
        _logger = logger;
        _commandFactory = commandFactory;
    }

    public IAccPointDevice? GetPointDevice(AccPoint? pointDTO, IVirtualPortConnect serialConnect)
    {
        IAccPointDevice? point = pointDTO.DevTypeId switch
        {
            1 => new SetPschDevice(pointDTO, serialConnect, _logger),
            2 => new SetPschDevice(pointDTO, serialConnect, _logger),
            3 => new Mercury201Device(pointDTO, serialConnect, _logger),
            4 => new Mercury230Device(pointDTO, serialConnect, _logger),
            5 => new Mercury230Device(pointDTO, serialConnect, _logger),
            6 => new Mercury230Device(pointDTO, serialConnect, _logger),
            7 => new Mercury230Device(pointDTO, serialConnect, _logger),
            _ => null,
        };
        var commands = _commandFactory?.Resolve(point.Family);
        point?.AddCommands(commands);
        return point;
    }
}
