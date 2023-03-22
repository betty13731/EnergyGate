using EnergyGate.DeviceFactory.Abstractions;
using EnergyGate.DeviceFactory.Implementation.Port;
using EnergyGate.Domen;
using EnergyGate.EntityFramework.Abstractions;
using EnergyGate.DeviceFactory.Implementation.Base;
using Microsoft.Extensions.Logging;

namespace EnergyGate.DeviceFactory.Implementation.Factory;

public class EnergyDeviceFactory
{
    private readonly AccPointFactory _pointFactory;
    private readonly ILogger<IBaseDevice> _logger;
    private readonly IPointDbHelper _dbHelper;
    public EnergyDeviceFactory(AccPointFactory pointFactory, IPointDbHelper dbHelper, ILogger<IBaseDevice> logger)
    {
        _pointFactory = pointFactory;
        _logger = logger;
        _dbHelper = dbHelper;
    }
    public IVirtualPort? GetPortDevice(VirtualPort? portDTO)
    {
        var port = portDTO?.TypeVirtualPort switch
        {
            TypeVirtualPort.USR => new UsrPortDevice(portDTO, _dbHelper, _logger),
            TypeVirtualPort.MOXA => new MoxaPortDevice(portDTO, _dbHelper, _logger),
            _ => new VirtualPortDevice(portDTO, _dbHelper, _logger),
        };
        var points = portDTO?.AccPoints.Select(p => _pointFactory.GetPointDevice(p, port.Connect)).ToList();
        port.AddPoints(points);
        return port;
    }
}
