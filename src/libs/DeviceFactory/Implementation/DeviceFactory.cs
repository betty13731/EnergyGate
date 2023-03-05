using EnergyGate.DeviceFactory.Abstractions;
using EnergyGate.Domen;
using EnergyGate.EntityFramework;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EnergyGate.DeviceFactory.Implementation;

public class EnergyDeviceFactory
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IDbContextFactory<PointDataContext> _dbContextFactory;
    private readonly ILogger<IBaseDevice> _logger;
    public EnergyDeviceFactory(IServiceProvider serviceProvider,IDbContextFactory<PointDataContext> dbContextFactory,ILogger<IBaseDevice> logger) 
    {
        _serviceProvider = serviceProvider;
        _dbContextFactory = dbContextFactory;
        _logger = logger;
    }
    public IVirtualPort GetPortDevice(VirtualPort? portDTO)
    {
        var port = portDTO?.TypeVirtualPort switch
        {
            TypeVirtualPort.USR => new UsrPortDevice(portDTO, _logger),
            TypeVirtualPort.MOXA => new MoxaPortDevice(portDTO, _logger),
            _ => new VirtualPortDevice(portDTO, _logger),
        };
        port.AddPoints(portDTO?.AccPoints.Select(p => GetPointDevice(p, port?.Connect)).ToArray());
        return port;
    }
    public IAccPointDevice? GetPointDevice(AccPoint pointDTO, IVirtualPortConnect serialConnect)
    {
        var commands = GetModelCommands(pointDTO.DevTypeId);

        return pointDTO.DevTypeId switch
        {
            1 => new SetPschDevice(pointDTO, commands, serialConnect, _dbContextFactory, _logger),
            2 => new SetPschDevice(pointDTO, commands, serialConnect, _dbContextFactory,   _logger),
            3 => new Mercury201Device(pointDTO, commands, serialConnect, _dbContextFactory, _logger),
            4 => new Mercury230Device(pointDTO, commands, serialConnect, _dbContextFactory, _logger),
            5 => new Mercury230Device(pointDTO, commands, serialConnect, _dbContextFactory, _logger),
            6 => new Mercury230Device(pointDTO, commands, serialConnect, _dbContextFactory, _logger),
            7 => new Mercury230Device(pointDTO, commands, serialConnect, _dbContextFactory, _logger),
            _ => null,
        };
    }
    public ModelCommands? GetModelCommands(int model) {
        var commands = model switch {
            1 => _serviceProvider.GetService(typeof(SetPschCommands)),
            2 => _serviceProvider.GetService(typeof(SetPschCommands)),
            3 => _serviceProvider.GetService(typeof(Mercury201Commands)),
            4 => _serviceProvider.GetService(typeof(Mercury230Commands)),
            5 => _serviceProvider.GetService(typeof(Mercury230Commands)),
            6 => _serviceProvider.GetService(typeof(Mercury230Commands)),
            7 => _serviceProvider.GetService(typeof(Mercury230Commands)),
            _ => null,
        };
        return (ModelCommands)commands;
    }
}
