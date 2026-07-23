using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using EnergyGate.Common.Enums;
using EnergyGate.Common.Options;
using EnergyGate.DeviceFactory.Implementation.Connect;

namespace EnergyGate.DeviceFactory.Implementation.Factory;

public class ConnectFactory
{ 
    public IVirtualPortConnect? GetConnect(VirtualPortDto portDto)
    {
        var family = portDto.Family == PortsFamily.USR ? ConnectFamily.Tcp : OperatingSystem.IsLinux() ? ConnectFamily.LinuxSerial: ConnectFamily.WinSerial;
      
        IVirtualPortConnect? connect = family switch
        {
            ConnectFamily.WinSerial => new SerialConnect(new ConnectOptions() 
                        { 
                        Serial = new SerialOptions { PortName = portDto.Name }
                    }),
            ConnectFamily.LinuxSerial => new LinuxSerial(new ConnectOptions() 
                        { 
                            Family = family,
                            Serial = new SerialOptions { PortName = portDto.Alias } 
                        }),
            ConnectFamily.Tcp => new TcpConnect(new ConnectOptions() 
                {
                       Family = family,
                       Tcp = new TcpOptions { Host = portDto.NetAddress, Port = int.TryParse(portDto.Alias, out int result)? result : 26 } 
                }),
            _ => null,
        };
        
        return connect;
    }
}
