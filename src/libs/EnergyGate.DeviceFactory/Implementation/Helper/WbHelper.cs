using EnergyGate.Common.Options;
using System.IO.Ports;
using System.Net;
using System.Text;
using System.Text.Json;

namespace EnergyGate.DeviceFactory.Implementation.Helper;

/// <summary>Настраивает параметры последовательного интерфейса устройства Wiren Board.</summary>
public class WbHelper : BaseConnectHelper
{
    private const string AuthPath = "auth";
    private bool _isCookie = false;
    private static readonly CookieContainer StaticCookieContainer = new();
    private static readonly HttpClientHandler StaticHttpClientHandler = new()
    {
        CookieContainer = StaticCookieContainer,
        UseCookies = true,
        AllowAutoRedirect = false,
    };
    private static readonly HttpClient StaticHttpClient = new(StaticHttpClientHandler)
    {
        Timeout = TimeSpan.FromSeconds(30)
    };

    public WbHelper() : base()
    {
        _currentParity = null;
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

        var authUrl = BuildAuthUrl(options.Tcp);

        // Сначала аутентифицируемся
        bool isAuthenticated = await TryAuthAsync(authUrl, options.Tcp);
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

        try
        {
            await SendSettingsRequestAsync(currentSettingsUrl, options.Tcp, targetParityValue);
        }
        catch
        {
            return false;
        }

        // Проверяем, что настройки изменились
        _currentParity = await TryReadSettingsAsync(currentSettingsUrl, options.Tcp);
     
        return _currentParity == options.Serial.Parity;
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
    private async Task<bool> TryAuthAsync(string url, TcpOptions? options = null)
    {    
        try
        {
            var data = new Dictionary<string, string>
            {
                { "login", options?.ApiUser ?? string.Empty },
                { "pass", options?.ApiPassHashed ?? string.Empty }
            };

            var json = JsonSerializer.Serialize(data);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await StaticHttpClient.PostAsync(url, content);
            response.EnsureSuccessStatusCode();
            var responseContent = await response.Content.ReadAsStringAsync();
            using JsonDocument doc = JsonDocument.Parse(responseContent);
            bool auth = doc.RootElement.GetProperty("auth").GetBoolean();

            if (auth)
            {
                var cookie = response.Headers.GetValues("Set-Cookie");
                if (!string.IsNullOrEmpty(cookie?.FirstOrDefault()))
                {
                    var cookieValue = cookie.FirstOrDefault().Split(';')[0]; // "session_id=xxx; ..."
                    var session = cookieValue.Split('=').Skip(1).FirstOrDefault();
                    if (!string.IsNullOrEmpty(session))
                    {
                        var cookieUri = new Uri($"http://{options?.Host}:{options?.ApiPort}");
                        if (!_isCookie)
                        {
                            StaticCookieContainer.Add(cookieUri, new Cookie("session_id", session));
                            _isCookie = true;
                        }
                        else
                        {
                            foreach (Cookie existingCookie in StaticCookieContainer.GetCookies(cookieUri))
                            {
                                if (existingCookie.Name == "session_id")
                                {
                                    existingCookie.Value = session;
                                    break;
                                }
                            }
                        }                          
                        return auth;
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
        StaticHttpClient.DefaultRequestHeaders.Add("Accept", "application/json");

        try
        {
            var response = await StaticHttpClient.GetAsync(url);
            response.EnsureSuccessStatusCode();
            var rawContent = await response.Content.ReadAsStringAsync();

            return ExtractSettingsFromResponse(rawContent, options.PortNumber);
        }
        catch (HttpRequestException)
        {
            return null;
        }
        catch (JsonException)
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
    private Parity? ExtractSettingsFromResponse(string responseContent, string portNumber)
    {
        try
        {
            using var doc = JsonDocument.Parse(responseContent);

            // Get the port object (e.g., "rs485_1")
            if (!doc.RootElement.TryGetProperty(portNumber, out var portElement))
            {
                return null;
            }

            // Extract parity value from the port object using WbParityIndicator constant
            if (portElement.TryGetProperty(ParityIndicator, out var parityElement))
            {
                return  MapParityValueToEnum(parityElement.GetString());
            }

            return null;
        }
        catch (JsonException)
        {
            return null;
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
        return $"http://{options.Host}:{options.ApiPort}/{SettingsPath}";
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
            Parity.None => "none",
            Parity.Odd => "odd",
            Parity.Even => "even",         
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
            "none" => Parity.None,
            "odd" => Parity.Odd,
            "even" => Parity.Even,        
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
    private async Task SendSettingsRequestAsync(string url, TcpOptions? options, string newParityValue)
    {      
        try
        {
            // Create settings JSON with only parity for the specified port
            // Using Dictionary to support dynamic port numbers (rs485_1, rs485_2, etc.)
            var portSettings = new Dictionary<string, object>
            {
                { ParityIndicator, newParityValue }
            };

            var settingsObject = new Dictionary<string, object>
            {
                { options.PortNumber, portSettings }
            };

            var settingsJson = JsonSerializer.Serialize(settingsObject);
            var content = new StringContent(settingsJson, Encoding.UTF8, "application/json");

            StaticHttpClient.DefaultRequestHeaders.Remove("Accept");
            StaticHttpClient.DefaultRequestHeaders.Add("Accept", "application/json");

            var response = await StaticHttpClient.PostAsync(url, content);
            response.EnsureSuccessStatusCode();
            await response.Content.ReadAsStringAsync();
        }
        catch (HttpRequestException)
        {
            // Request failed
        }
        catch (JsonException)
        {
            // JSON serialization failed
        }
        catch (Exception)
        {
            // Other exception occurred
        }
    }
}
