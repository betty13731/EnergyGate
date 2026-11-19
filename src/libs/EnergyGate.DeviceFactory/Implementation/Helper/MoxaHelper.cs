using EnergyGate.Common.Abstractions;
using EnergyGate.Common.Enums;
using EnergyGate.Common.Options;
using System.IO.Ports;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace EnergyGate.DeviceFactory.Implementation.Helper;

/// <summary>Настраивает последовательный интерфейс преобразователя Moxa через его веб-интерфейс.</summary>
public class MoxaHelper : BaseConnectHelper
{
    private const string AuthPath = "favicon.ico";
    private const string ConfigPath = "Set.htm?";
    private const string RebootPath = "09Set.htm?Submit=Submit";
    protected static readonly CookieContainer StaticCookieContainer = new();
    private static readonly HttpClientHandler StaticHttpClientHandler = new()
    {
        CookieContainer = StaticCookieContainer,
        UseCookies = true,
        AllowAutoRedirect = false
    };
    protected virtual string BuildRebootUrl(TcpOptions options)
    {
        return $"http://{options.Host}:{options.ApiPort}/{RebootPath}";
    }
    protected static readonly HttpClient StaticHttpClient = new(StaticHttpClientHandler)
    {
        Timeout = TimeSpan.FromSeconds(30)
    };
    private string? _hashPassword;

    public MoxaHelper() : base()
    {
        _currentParity = null;
        SettingsPath = "03RS4859.htm?Port=";
        ParityIndicator = "choose(\"Parity\",";
    }

    public override async Task<bool> ModifyConnect(ConnectOptions options)
    {
        if (_currentParity.HasValue && _currentParity.Value == options.Serial.Parity)
        {
            return true;
        }
        if (string.IsNullOrEmpty(options.Tcp.Host) || int.Parse(options.Tcp.Port) <= 0)
        {
            return false;
        }     
       

        // Сначала аутентифицируемся
        bool isAuthenticated = await TryAuthAsync(options.Tcp);
      
        if (!isAuthenticated)
        {
            return false;
        }

        // Читаем текущие настройки
        var currentSettingsUrl = BuildSettingsUrl(options.Tcp);
        _currentParity = await TryReadSettingsAsync(currentSettingsUrl, options.Tcp);

        if (_currentParity == null)
        {
            return false;
        }

        if (_currentParity == options.Serial.Parity)
        {
            return true;
        }

        var targetParityValue = MapParityToValue(options.Serial.Parity);

        var changeSettingsUrl = BuildChangeSettingsUrl(options.Tcp, targetParityValue);
        try
        {
            await SendSettingsRequestAsync(changeSettingsUrl, options.Tcp);
        }
        catch
        {
            return false;
        }
        try
        {
            var result = await RebootAsync(BuildRebootUrl(options.Tcp), options.Tcp);
            if (!result) return false;
        }
        catch
        {
            return false;
        }

        // Проверяем, что настройки изменились
        _currentParity = await TryReadSettingsAsync(currentSettingsUrl, options.Tcp);

        return _currentParity == options.Serial.Parity;
    }
    private string GetHashedPassword(string password)
    {
        using (MD5 md5 = MD5.Create())
        {
            byte[] retVal = md5.ComputeHash(Encoding.UTF8.GetBytes(password));
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < retVal.Length; i++)
            {
                sb.Append(retVal[i].ToString("x2"));
            }
            return sb.ToString();
        }
    }

    /// <summary>
    /// Asynchronously authenticates with the remote device using provided credentials.
    /// </summary>
    /// <param name="url">The authentication endpoint URL</param>
    /// <param name="options">TCP connection options containing credentials</param>
    /// <returns>The session ID if authentication succeeds; null otherwise</returns>
    /// <remarks>
    /// The method performs the following steps:
    /// 1. Constructs Basic Auth header from credentials
    /// 2. Sends POST request with login/password JSON payload
    /// 3. Extracts session_id from Set-Cookie response header
    /// 4. Stores the cookie in the static CookieContainer for subsequent requests
    /// </remarks>
    public override async Task<bool> TryAuthAsync(TcpOptions? options = null)
    {
        if (_hashPassword == null)
        {
            _hashPassword = GetHashedPassword(options.ApiPassHashed);
        }

        var authUrl = BuildAuthUrl(options);

        var cookieUri = new Uri($"http://{options?.Host}:{options?.ApiPort}");

        var _isCookie = false;
        foreach (Cookie existingCookie in StaticCookieContainer.GetCookies(cookieUri))
        {
            existingCookie.Expired = true;
            _isCookie = true;
        }
     
        try
        {           
            var response = await StaticHttpClient.GetAsync(authUrl);
            response.EnsureSuccessStatusCode();

            if (response.Headers.TryGetValues("Set-Cookie", out var values))
            {
                var cookie = values.FirstOrDefault();
                if (!string.IsNullOrEmpty(cookie))
                {
                    var cookieValue = cookie.Split(';')[0]; // "session_id=xxx; ..."
                    var chall = cookieValue.Split('=').Skip(1).FirstOrDefault();
                    if (!string.IsNullOrEmpty(chall))
                    {
                        if (_isCookie)
                        {
                            foreach (Cookie existingCookie in StaticCookieContainer.GetCookies(cookieUri))
                            {
                                if (existingCookie.Name == "ChallID")
                                {
                                    existingCookie.Value = chall;
                                    break;
                                }
                            }
                        }
                        else
                        {
                            StaticCookieContainer.Add(cookieUri, new Cookie("ChallID", chall));
                            StaticCookieContainer.Add(cookieUri, new Cookie("MoxaPass", _hashPassword));
                        }
                        return true;
                    }
                }
            }
            
            return false;
        }
        catch (HttpRequestException)
        {
            return false;
        }
        catch (Exception)
        {
            return false;
        }
      
    }

    /// <summary>
    /// Asynchronously retrieves the current device settings (complete RS485 configuration).
    /// </summary>
    /// <param name="url">The settings endpoint URL</param>
    /// <param name="options">TCP connection options (not used in current implementation)</param>
    /// <returns>The complete RS485 settings if retrieval succeeds; null otherwise</returns>
    /// <remarks>
    /// Prerequisites:
    /// - Session must be authenticated
    /// - Uses the static HttpClient with shared CookieContainer for cookie management
    /// 
    /// The method performs the following steps:
    /// 1. Validates that a session ID exists
    /// 2. Sends GET request to retrieve settings
    /// 3. Parses JSON response to extract complete RS485 configuration
    /// </remarks>
    private async Task<Parity?> TryReadSettingsAsync(string url, TcpOptions? options = null)
    {     
        if (string.IsNullOrEmpty(options?.PortNumber))
        {
            return null;
        }
       
        StaticHttpClient.DefaultRequestHeaders.Remove("Accept");
        StaticHttpClient.DefaultRequestHeaders.Add("Accept", "text/html");

        try
        {
            var response = await StaticHttpClient.GetAsync(url);
            response.EnsureSuccessStatusCode();
            var rawContent = await response.Content.ReadAsStringAsync();

            return ExtractSettingsFromResponse(rawContent);
        }
        catch (HttpRequestException)
        {
            return null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// Extracts the parity value for a specific RS485 port from the device JSON response.
    /// </summary>
    /// <param name="responseContent">The raw JSON response content from the device</param>
    /// <param name="portNumber">The port number/name (e.g., "rs485_1", "rs485_2")</param>
    /// <returns>The parity string value ("none", "odd", "even", "mark", "space") if parsing succeeds; null otherwise</returns>
    /// <remarks>
    /// Expected response format: JSON with dynamic port structure:
    /// {
    ///   "rs485_1": {
    ///     "parity": "odd",
    ///     "baudrate": 9600,
    ///     ...other settings...
    ///   }
    /// }
    /// or
    /// {
    ///   "rs485_2": {
    ///     "parity": "even",
    ///     ...
    ///   }
    /// }
    /// </remarks>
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

    /// <summary>
    /// Builds the authentication endpoint URL.
    /// </summary>
    /// <param name="options">TCP connection options</param>
    /// <returns>The full authentication endpoint URL</returns>
    private string BuildAuthUrl(TcpOptions options)
    {
        return $"http://{options.Host}:{options.ApiPort}/{AuthPath}";
    }

    /// <summary>
    /// Builds the settings endpoint URL for retrieving current device configuration.
    /// </summary>
    /// <param name="options">TCP connection options</param>
    /// <returns>The full settings endpoint URL</returns>
    private string BuildSettingsUrl(TcpOptions options)
    {
        return $"http://{options.Host}:{options.ApiPort}/{SettingsPath}{options.PortNumber}";
    }
    private string BuildChangeSettingsUrl(TcpOptions options, string parityValue)
    {
        return $"http://{options.Host}:{options.ApiPort}/{ConfigPath}" +
            $"PortAlias=&BaudRate=12&DataBits=3&StopBits=0&Parity={parityValue}&FlowCtrl=0&FIFO=1&IfType=2&PortNo={options.PortNumber}&Submit=Submit&setfunc=Serial";
    }
    /// <summary>
    /// Builds the settings change endpoint URL with query parameters.
    /// </summary>
    /// <param name="tcpOptions">TCP connection options</param>
    /// <param name="parityValue">The numeric parity value to apply (1-5)</param>
    /// <returns>The full settings endpoint URL with parameters</returns>

    /// <summary>
    /// Maps a Parity enum value to its string device representation.
    /// </summary>
    /// <param name="parity">The Parity enum value</param>
    /// <returns>The string parity value ("none", "odd", "even")</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when an unsupported parity value is provided</exception>
    protected override string MapParityToValue(Parity parity)
    {
        return parity switch
        {
            Parity.None => "00",
            Parity.Odd => "08",
            Parity.Even => "24",         
            _ => throw new ArgumentOutOfRangeException(nameof(parity), $"Unknown parity value: {parity}"),
        };
    }

    /// <summary>
    /// Maps a string parity value to the corresponding Parity enum.
    /// </summary>
    /// <param name="value">The parity value as string ("none", "odd", "even", "mark", "space")</param>
    /// <returns>The corresponding Parity enum value</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when an invalid parity value is provided</exception>
    protected override Parity MapParityValueToEnum(string value)
    {
        return (value?.ToLowerInvariant()) switch
        {
            "0" => Parity.None,
            "1" => Parity.Odd,
            "2" => Parity.Even,
            "3" => Parity.Mark,
            "4" => Parity.Space,            
            _ => throw new ArgumentOutOfRangeException($"Unknown parity value: {value}"),
        };
    }

    /// <summary>
    /// Sends a configuration change request to the remote device via JSON POST.
    /// </summary>
    /// <param name="url">The settings endpoint URL</param>
    /// <param name="options">TCP connection options containing credentials for authentication</param>
    /// <param name="currentSettings">The current device settings</param>
    /// <param name="newParityValue">The new parity value to apply</param>
    /// <remarks>
    /// Sends a JSON POST request with the complete RS485 configuration including the updated parity.
    /// Failures are caught and logged but do not throw exceptions.
    /// The request uses the static HttpClient with the established session cookie.
    /// </remarks>
    /// <summary>
    /// Sends a parity configuration change request to the remote device via JSON POST.
    /// </summary>
    /// <param name="url">The settings endpoint URL</param>
    /// <param name="options">TCP connection options containing credentials for authentication</param>
    /// <param name="newParityValue">The new parity value to apply (e.g., "odd", "even")</param>
    /// <param name="portNumber">The port number/name (e.g., "rs485_1")</param>
    /// <remarks>
    /// Sends a JSON POST request with only the parity value for the specified port.
    /// Failures are caught and logged but do not throw exceptions.
    /// The request uses the static HttpClient with the established session cookie.
    /// </remarks>
    protected virtual async Task SendSettingsRequestAsync(string url, TcpOptions? options)
    {
      
        StaticHttpClient.DefaultRequestHeaders.Remove("Accept");
        StaticHttpClient.DefaultRequestHeaders.Add("Accept", "text/html");
     
        var response = await StaticHttpClient.GetAsync(url);
        response.EnsureSuccessStatusCode();
        await response.Content.ReadAsStringAsync();
    }
    public async Task<bool> RebootAsync(string url, TcpOptions options)
    {
        var result = false;
        try
        {
            StaticHttpClient.DefaultRequestHeaders.Remove("Accept");
            StaticHttpClient.DefaultRequestHeaders.Add("Accept", "text/html");

            var response = await StaticHttpClient.GetAsync(url);
            response.EnsureSuccessStatusCode();
        }
        catch
        {

        }
        finally
        {
            await Task.Delay(5000);
            var status = await NetExtensions.GetIPStatusSuccess(options.Host);
            result = status.ObjStatus == Status.Success;
        }
        return result;
    }
}
