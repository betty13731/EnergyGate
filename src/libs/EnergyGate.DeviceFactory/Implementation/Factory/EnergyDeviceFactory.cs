using EnergyGate.DeviceFactory.Implementation.Port;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.DeviceFactory.Abstractions;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;

namespace EnergyGate.DeviceFactory.Implementation.Factory;

/// <summary>Создаёт рабочий виртуальный порт и подключает к нему приборы из DTO.</summary>
public class EnergyDeviceFactory
{
    private readonly ConnectFactory _connectFactory;
    private readonly AccPointFactory _pointFactory;
    private readonly IDeviceDataGateway _deviceDataGateway;
    public EnergyDeviceFactory(ConnectFactory connectFactory, AccPointFactory pointFactory, IDeviceDataGateway deviceDataGateway)
    {
        _connectFactory = connectFactory;
        _pointFactory = pointFactory;
        _deviceDataGateway = deviceDataGateway;
    }
    public IVirtualPort? GetPortDevice(VirtualPortDto? portDTO)
    {
        IVirtualPort? port = new VirtualDevice(portDTO, _connectFactory.GetConnect(portDTO), _deviceDataGateway);
      
        var points = portDTO?.AccPoints.Select(p => _pointFactory.GetPointDevice(p)).ToList();
        port?.AddPoints(points);
        return port;
    }
}
