using EnergyGate.DeviceFactory.Implementation.Point;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;

namespace EnergyGate.DeviceFactory.Implementation.Factory;

/// <summary>Создаёт драйвер прибора по семейству точки учёта.</summary>
public class AccPointFactory
{
    private readonly PCommandFactory? _commandFactory;
    public AccPointFactory(PCommandFactory? commandFactory)
    {
        _commandFactory = commandFactory;
    }

    public IAccPointDevice? GetPointDevice(AccPointDto? pointDTO)
    { 
        IAccPointDevice? point = pointDTO?.Family switch
        {
            Common.Enums.PointsFamily.SetPsh => new SetPsch(pointDTO),
            Common.Enums.PointsFamily.Mercury201  => new Mercury201(pointDTO),
            Common.Enums.PointsFamily.Mercury234 => new Mercury234(pointDTO),
            Common.Enums.PointsFamily.Mercury230 => new Mercury230(pointDTO),
            _ => null,
        };
        var commands = _commandFactory?.Resolve(point.Family);
        point?.AddCommands(commands);
        return point;
    }
}
