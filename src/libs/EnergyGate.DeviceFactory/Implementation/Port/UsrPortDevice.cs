using Duende.IdentityModel.Client;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.DeviceFactory.Abstractions.Base;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
namespace EnergyGate.DeviceFactory.Implementation.Port;

public class UsrPortDevice : VirtualPortDevice
{
    private string _userName = "admin";
    private string _userPassword = "1,380";
    private string? _changesettingsRequest;
    private string? _rebootRequest;
    public UsrPortDevice(VirtualPortDto portDto, IVirtualPortConnect portConnect, IPointDataService pointDataService) : base(portDto, portConnect, pointDataService)
    {
        
        _rebootRequest = $"http://{_portDto?.NetAddress}/login.cgi";
        _changesettingsRequest = $"http://{_portDto?.NetAddress}/config.cgi?port=0&br=9600&bc=8&parity=1&stop=1&flow=1&tim=0&num=0&hebt=www.usr.cn&srm=1&srz=30&tnmode=3&mbtp=0&tcpstx=9&ticken=0&urh=16&urf=1&url=%2F1.php%3F&hhr=User_Agent%3A+Mozilla%2F4.0%0D%0A&tlp=26&srh=86400&srq=3&ura=10&rtt=200&hebn=www.usr.cn&srp=1&srr=30&sru=0&regt=www.usr.cn&srt=1&lde0=&lpa0=&tnbode=7&urb1=192.168.0.201&trb=20108";
    }

    public override async void RebootDevice()
    {
        var attempts = 5;
        while (attempts != 0)
        {
            try
            {
                using var client = new HttpClient();
                client.SetBasicAuthentication(_userName, _userPassword);
                using var response = await client.GetStreamAsync(_rebootRequest);
                var reader = new StreamReader(response);
                ChangeStatus(Status.Failed, reader.ReadToEnd());
            }
            catch (Exception ex)
            {
                ChangeStatus(Status.Failed, $"RebootUSR {this} {ex.Message}");
            }
            var result = await CheckStatus();
            if (result is Status.TimedOut)
            {
                break;
            }
            attempts--;
        }
    }
}
