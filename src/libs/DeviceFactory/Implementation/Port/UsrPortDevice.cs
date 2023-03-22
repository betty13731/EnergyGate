using EnergyGate.DeviceFactory.Abstractions;
using Microsoft.Extensions.Logging;
using System.Net.NetworkInformation;
using IdentityModel.Client;
using EnergyGate.Domen;
using EnergyGate.EntityFramework.Abstractions;
using EnergyGate.DeviceFactory.Implementation.Base;

namespace EnergyGate.DeviceFactory.Implementation.Port;

public class UsrPortDevice : VirtualPortDevice
{
    private string? rebootRequest;
    public UsrPortDevice(VirtualPort virtualPortDTO, IPointDbHelper dbHelper, ILogger<IBaseDevice> logger) : base(virtualPortDTO, dbHelper, logger)
    {
        rebootRequest = $"http://{portDTO?.NetAddress}/login.cgi";
    }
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
                        _logger?.LogInformation(reader.ReadToEnd());
                    }
                }
            }
            catch (Exception ex)
            {
                _logger?.LogError($"RebootUSR {this} {ex.Message}");
            }

            if (GetIPStatus().Equals(IPStatus.TimedOut))
            {
                break;
            }
            attempts--;
        }
    }
}
