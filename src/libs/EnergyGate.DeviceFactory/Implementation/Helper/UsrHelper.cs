using System.IO.Ports;
using EnergyGate.Common.Options;
using EnergyGate.Common.Abstractions;
using EnergyGate.Common.Enums;

namespace EnergyGate.DeviceFactory.Implementation.Helper;

/// <summary>Настраивает параметры последовательного интерфейса преобразователя USR.</summary>
public class UsrHelper : BaseConnectHelper
{
    private const string ConfigPath = "config.cgi";
    private const string RebootPath = "login.cgi";

    public UsrHelper() : base()
    {
        ParityIndicator = "var par = ";
        SettingsPath = "sernet1.shtml";
        _currentParity = null;
    }

    public override async Task<bool> ModifyConnect(ConnectOptions options)
    {
        var _options = options;
        if (_currentParity.HasValue && _currentParity.Value == options.Serial.Parity)
        {
            return true;
        }
        if (string.IsNullOrEmpty(options.Tcp.Host) || int.Parse(options.Tcp.Port) <= 0)
        {
            return false;
        }

        var settingsUrl = BuildSettingsUrl(_options.Tcp);

        _currentParity = await TryReadSettingsAsync(settingsUrl, _options.Tcp);
        if (_currentParity == null)
        {
            return false;
        }

        if (_currentParity == options.Serial.Parity)
        {
            return true;
        }

        var targetParityValue = MapParityToValue(_options.Serial.Parity);
        var changeUrl = BuildChangeSettingsUrl(_options.Tcp, targetParityValue);

        try
        {
            await SendSettingsRequestAsync(changeUrl,_options.Tcp);
        }
        catch
        {
            return false;
        }
        try
        {
            var result = await RebootAsync(BuildRebootUrl(_options.Tcp), _options.Tcp);
            if (!result) return false;
        }
        catch
        {
            return false;
        }
        _currentParity = await TryReadSettingsAsync(settingsUrl,_options.Tcp);
        return _currentParity == _options.Serial.Parity;
    }
    public override async Task<bool> TryAuthAsync(TcpOptions? options = null) => true;
   
    private async Task<Parity?> TryReadSettingsAsync(string url, TcpOptions options)
    {
        using var client = CreateHttpClient(options.ApiUser, options.ApiPassHashed);
        try
        {           
            var response = await client.GetAsync(url);
            response.EnsureSuccessStatusCode();
            var content = await response.Content.ReadAsStringAsync();
            return ExtractSettingsFromResponse(content);
        }
        catch
        {
            return null;
        }
    }
    private Parity? ExtractSettingsFromResponse(string responseContent)
    {
        try
        {
            var parityIndex = responseContent.IndexOf(ParityIndicator, StringComparison.Ordinal);
            if (parityIndex == -1)
            {
                return null;
            }

            var parityValue = responseContent.Substring(parityIndex + ParityIndicator.Length, 1);

            return MapParityValueToEnum(parityValue);
        }
        catch (Exception)
        {
            return null;
        }
    }
    private string BuildRebootUrl(TcpOptions options)
    {
        return $"http://{options.Host}:{options.ApiPort}/{RebootPath}";
    }
    private string BuildSettingsUrl(TcpOptions options)
    {
        return $"http://{options.Host}:{options.ApiPort}/{SettingsPath}?{options.PortNumber}";
    }

    private string BuildChangeSettingsUrl(TcpOptions options,string parityValue)
    {
        return $"http://{options.Host}:{options.ApiPort}/{ConfigPath}" +
            $"?port={options.PortNumber}" +
            $"&br=9600" +
            $"&bc=8" +
            $"&parity={parityValue}" +
            $"&stop=1" +
            $"&flow=1" +
            $"&tim=0" +
            $"&num=0" +
            $"&srf=1" +
            $"&hebt=www.usr.cn" +
            $"&srm=1" +
            $"&srz=30" +
            $"&tnmode=3" +
            $"&mbtp=0" +
            $"&tcpstx=9" +
            $"&ticken=0" +
            $"&urh=16" +
            $"&urf=1" +
            $"&url=%2F1.php%3F" +
            $"&hhr=User_Agent%3A+Mozilla%2F4.0%0D%0A" +
            $"&tlp={options.PortNumber}" +
            $"&srh=86400" +
            $"&srq=3" +
            $"&ura=10" +
            $"&rtt=200" +
            $"&hebn=www.usr.cn" +
            $"&srp=1" +
            $"&srr=30" +
            $"&sru=0" +
            $"&regt=www.usr.cn" +
            $"&srt=1" +
            $"&lde0=" +
            $"&lpa0=" +
            $"&tnbode=7" +
            $"&urb1=192.168.0.201" +
            $"&trb=20108";
    }

    private async Task SendSettingsRequestAsync(string url, TcpOptions options)
    {
        using var client = CreateHttpClient(options.ApiUser, options.ApiPassHashed);
        var response = await client.GetAsync(url);
        response.EnsureSuccessStatusCode();
        await response.Content.ReadAsStringAsync();
    }


    public async Task<bool> RebootAsync(string url, TcpOptions options)
    {
        var result = false;
        try
        {
            using var client = CreateHttpClient(options.ApiUser, options.ApiPassHashed);
            var response = await client.GetAsync(url);
            response.EnsureSuccessStatusCode();
        }
        catch
        {

        }
        finally
        {
            await Task.Delay(3000);
            var status = await NetExtensions.GetIPStatusSuccess(options.Host);
            result = status.ObjStatus == Status.Success;
        }
        return result;
    }
   
}
