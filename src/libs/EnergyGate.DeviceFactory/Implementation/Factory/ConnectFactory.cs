using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using EnergyGate.Common.Enums;
using EnergyGate.Common.Options;
using EnergyGate.DeviceFactory.Implementation.Connect;
using EnergyGate.DeviceFactory.Implementation.Helper;

namespace EnergyGate.DeviceFactory.Implementation.Factory;

/// <summary>Выбирает реализацию последовательного или TCP-подключения виртуального порта.</summary>
public class ConnectFactory
{ 
    public IVirtualPortConnect? GetConnect(VirtualPortDto portDto)
    {
        var isLinux = OperatingSystem.IsLinux();
        
        var helper = portDto.Family == PortsFamily.MOXA ? new MoxaHelper() : null;
        
        IVirtualPortConnect? connect = portDto.Connect switch
        {
            ConnectFamily.Serial => 
                isLinux ? new LinuxSerial(new ConnectOptions()
                     {
                        Family = portDto.Connect,
                        Serial = new SerialOptions { PortName = portDto.Alias }
                     }) 
                     : new SerialConnect(new ConnectOptions() 
                     { 
                         Serial = new SerialOptions { PortName = portDto.Name }
                     }),
            
            ConnectFamily.Tcp => new TcpConnect(new ConnectOptions() 
                {
                       Family = portDto.Connect,
                       Tcp = new TcpOptions
                       {
                           Host = portDto.NetAddress,
                           Port = portDto.Alias,
                           ApiUser = portDto.ApiUser,
                           ApiPassHashed = portDto.ApiPassHashed,
                           ApiPort = portDto.ApiPort,
                           PortNumber = portDto.PortNumber
                       } 
                }, helper),
            _ => null,
        };
        
        return connect;
    }
}
