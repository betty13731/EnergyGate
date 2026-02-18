using EnergyGate.DeviceFactory.Implementation.Port;
using EnergyGate.Core.BusinessLogic.Contracts;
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
        IVirtualPort? port = portDTO?.Family switch
        {
            PortsFamily.COM => new VirtualDevice(portDTO, _pointDataService),
            PortsFamily.USR => new UsrPortDevice(portDTO, _pointDataService),
            PortsFamily.MOXA => new MoxaPortDevice(portDTO, _pointDataService),
            PortsFamily.UNKNOWN => new VirtualDevice(portDTO, _pointDataService)
        };
        var points = portDTO?.AccPoints.Select(p => _pointFactory.GetPointDevice(p)).ToList();
        port?.AddPoints(points);
        return port;
    }
}
