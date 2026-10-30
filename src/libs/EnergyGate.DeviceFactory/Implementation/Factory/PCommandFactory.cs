using EnergyGate.Common.Enums;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;

namespace EnergyGate.DeviceFactory.Implementation.Factory;

/// <summary>Находит набор команд, соответствующий семейству прибора.</summary>
public class PCommandFactory
{
    private readonly IEnumerable<IPCommands> _pCommandModels;
    public PCommandFactory(IEnumerable<IPCommands> pCommandModels) => _pCommandModels = pCommandModels;
    
    public IPCommands? Resolve(PointsFamily family)
    {
        var commands = _pCommandModels.FirstOrDefault(m => m.Family.Equals(family));
        if (commands is null) throw new ArgumentException($"No modelcommands with type {family} could be found");
        return commands;
    }
}
