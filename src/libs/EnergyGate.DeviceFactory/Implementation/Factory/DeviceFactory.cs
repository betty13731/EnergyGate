using EnergyGate.DeviceFactory.Implementation.Port;
using EnergyGate.Core.BusinessLogic.Contracts;
using Microsoft.Extensions.Logging;
using EnergyGate.Common.Enums;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using EnergyGate.Core.BusinessLogic.Abstractions;

namespace EnergyGate.DeviceFactory.Implementation.Factory;

public class EnergyDeviceFactory
{
    private readonly AccPointFactory _pointFactory;
    private readonly IPointDataService _pointDataService;
    public EnergyDeviceFactory(AccPointFactory pointFactory, IPointDataService pointDataService)
    {
        _pointFactory = pointFactory;
        _pointDataService = pointDataService;
    }
    public IVirtualPort? GetPortDevice(VirtualPortDto? portDTO)
    {
        IVirtualPort? port = portDTO?.TypeVirtualPort switch
        {
            TypeVirtualPort.USR => new UsrPortDevice(portDTO, _pointDataService),
            TypeVirtualPort.MOXA => new MoxaPortDevice(portDTO, _pointDataService),
            TypeVirtualPort.UNKNOWN => new VirtualDevice(portDTO, _pointDataService)
        };
        var points = portDTO?.AccPoints.Select(p => _pointFactory.GetPointDevice(p)).ToList();
        port?.AddPoints(points);
        return port;
    }
}
