using Duende.IdentityModel.Client;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.DeviceFactory.Abstractions.Base;
namespace EnergyGate.DeviceFactory.Implementation.Port;

public class UsrPortDevice : VirtualPortDevice
{
    private string? rebootRequest;
    public UsrPortDevice(VirtualPortDto virtualPortDTO, IPointDataService pointDataService) : base(virtualPortDTO, pointDataService)
        => rebootRequest = $"http://{_portDto?.NetAddress}/login.cgi";

    public override async void RebootDevice()
    {
        var attempts = 5;
        while (attempts != 0)
        {
            try
            {
                using (var client = new HttpClient())
                {
                    client.SetBasicAuthentication("admin", "1,380");
                    using (var response = await client.GetStreamAsync(rebootRequest))
                    {
                        var reader = new StreamReader(response);
                        ChangeStatus(Status.Failed,reader.ReadToEnd());
                    }
                }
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
