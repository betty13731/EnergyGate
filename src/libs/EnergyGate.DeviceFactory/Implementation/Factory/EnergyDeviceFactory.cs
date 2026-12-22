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
    private readonly IPollingDataGateway _pollingDataGateway;
    public EnergyDeviceFactory(ConnectFactory connectFactory, AccPointFactory pointFactory, IPollingDataGateway pollingDataGateway)
    {
        _connectFactory = connectFactory;
        _pointFactory = pointFactory;
        _pollingDataGateway = pollingDataGateway;
    }
    public IVirtualPort? GetPortDevice(VirtualPortDto? portDTO)
    {
        IVirtualPort? port = new VirtualDevice(portDTO, _connectFactory.GetConnect(portDTO), _pollingDataGateway);
      
        var points = portDTO?.AccPoints.Select(p => _pointFactory.GetPointDevice(p)).ToList();
        port?.AddPoints(points);
        return port;
    }
}
