using EnergyGate.DeviceFactory.Implementation.Port;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using EnergyGate.Core.BusinessLogic.Abstractions;

namespace EnergyGate.DeviceFactory.Implementation.Factory;

/// <summary>Создаёт рабочий виртуальный порт и подключает к нему приборы из DTO.</summary>
public class EnergyDeviceFactory
{
    private readonly ConnectFactory _connectFactory;
    private readonly AccPointFactory _pointFactory;
    private readonly IPointDataService _pointDataService;
    public EnergyDeviceFactory(ConnectFactory connectFactory, AccPointFactory pointFactory, IPointDataService pointDataService)
    {
        _connectFactory = connectFactory;
        _pointFactory = pointFactory;
        _pointDataService = pointDataService;
    }
    public IVirtualPort? GetPortDevice(VirtualPortDto? portDTO)
    {
        IVirtualPort? port = new VirtualDevice(portDTO, _connectFactory.GetConnect(portDTO), _pointDataService);
      
        var points = portDTO?.AccPoints.Select(p => _pointFactory.GetPointDevice(p)).ToList();
        port?.AddPoints(points);
        return port;
    }
}
