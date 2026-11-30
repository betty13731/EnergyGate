using EnergyGate.Common.Options;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace EnergyGate.DeviceFactory.Implementation.Helper;

/// <summary>Implements the Moxa web flow captured from the 192.168.164.250 device.</summary>
public class MoxaHelper2 : MoxaHelper
{
    private const string LoginPath = "home.htm";
    private const string SettingsPathV2 = "03all.htm?Port=";
    private const string SetPath = "Set.htm?";
    private const string RebootPath = "09Set.htm?token_text=";
    private string? _rebootTokenText;

    public MoxaHelper2()
    {
        SettingsPath = SettingsPathV2;
    }

    public override async Task<bool> TryAuthAsync(TcpOptions? options = null)
    {
        if (options is null || string.IsNullOrWhiteSpace(options.Host) || string.IsNullOrWhiteSpace(options.ApiPort))
            return false;

        var cookieUri = new Uri($"http://{options.Host}:{options.ApiPort}");

        _rebootTokenText = null;
        var password = options.ApiPassHashed ?? string.Empty;
        if (password.Length > 15 || password.Any(character => character > 126))
            return false;

        try
        {
            using var challengeResponse = await StaticHttpClient.GetAsync(BuildUrl(options, LoginPath));
            challengeResponse.EnsureSuccessStatusCode();

            var loginPage = await challengeResponse.Content.ReadAsStringAsync();
            var challengeMatch = Regex.Match(loginPage,
                @"set\([""']FakeChallenge[""']\s*,\s*[""'](?<challenge>[0-9a-fA-F]{64})[""']\)",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (!challengeMatch.Success)
                return IsAuthenticatedPage(loginPage, cookieUri);

            var challenge = challengeMatch.Groups["challenge"].Value;
            var moxaPassword = EncodePassword(password, challenge);
            var moxaPassCookie = StaticCookieContainer.GetCookies(cookieUri)["MoxaPass"];
            if (moxaPassCookie is null)
                StaticCookieContainer.Add(cookieUri, new Cookie("MoxaPass", moxaPassword, "/"));
            else
                moxaPassCookie.Value = moxaPassword;

            var loginQuery = $"Password={moxaPassword}&Submit=Submit&token_text=&FakeChallenge={challenge}";
            using var loginResponse = await StaticHttpClient.GetAsync(BuildUrl(options, $"{LoginPath}?{loginQuery}"));
            loginResponse.EnsureSuccessStatusCode();
            var authenticatedPage = await loginResponse.Content.ReadAsStringAsync();

            return IsAuthenticatedPage(authenticatedPage, cookieUri);
        }
        catch (HttpRequestException)
        {
            return false;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    private static bool IsAuthenticatedPage(string content, Uri cookieUri)
    {
        var cookie = StaticCookieContainer.GetCookies(cookieUri)["ChallID"];
        return cookie is not null && !string.IsNullOrEmpty(cookie.Value)
            && Regex.IsMatch(content, @"<frame\b[^>]*\bsrc\s*=\s*[""']?top\.htm(?:[""'\s>])",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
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

        var settingsUrl = BuildUrl(options.Tcp,
            $"{SettingsPath}{Uri.EscapeDataString(options.Tcp.PortNumber)}");
        var settings = await ReadSettingsAsync(settingsUrl);
        if (settings is null)
            return false;

        _currentParity = MapParityValueToEnum(settings.Parity);
        if (_currentParity == options.Serial.Parity)
            return true;

        var changeUrl = BuildSettingsChangeUrl(options.Tcp, settings, MapParityToValue(options.Serial.Parity));
        try
        {
            await SendSettingsRequestAsync(changeUrl, options.Tcp);
            if (!await RebootAsync(BuildRebootUrl(options.Tcp), options.Tcp))
                return false;

            if (!await TryAuthAsync(options.Tcp))
                return false;

            settings = await ReadSettingsAsync(settingsUrl);
            if (settings is null)
                return false;

            _currentParity = MapParityValueToEnum(settings.Parity);
            return _currentParity == options.Serial.Parity;
        }
        catch (HttpRequestException exception)
        {
            System.Diagnostics.Trace.TraceError("Moxa settings request failed; HTTP status: {0}.", exception.StatusCode);
            return false;
        }
        catch (InvalidDataException exception)
        {
            System.Diagnostics.Trace.TraceError("Moxa settings response was invalid: {0}", exception.Message);
            return false;
        }
    }

    protected override async Task SendSettingsRequestAsync(string url, TcpOptions? options)
    {
        using var response = await StaticHttpClient.GetAsync(url);
        response.EnsureSuccessStatusCode();

        var content = await response.Content.ReadAsStringAsync();
        _rebootTokenText = ReadScriptValue(content, "token_text", "[A-Za-z0-9]{16}")
            ?? throw new InvalidDataException("Moxa settings response did not contain the reboot token.");
    }

    protected override string BuildRebootUrl(TcpOptions options)
    {
        if (string.IsNullOrWhiteSpace(_rebootTokenText))
            throw new InvalidOperationException("Moxa reboot token is not available.");

        return BuildUrl(options, $"{RebootPath}{Uri.EscapeDataString(_rebootTokenText)}");
    }

    private static async Task<SerialSettings?> ReadSettingsAsync(string url)
    {
        using var response = await StaticHttpClient.GetAsync(url);
        response.EnsureSuccessStatusCode();
        var content = await response.Content.ReadAsStringAsync();

        var parity = ReadChooseValue(content, "Parity");
        var token = ReadScriptValue(content, "token_text", "[A-Za-z0-9]{16}");
        var baudRate = ReadChooseValue(content, "BaudRate");
        var dataBits = ReadChooseValue(content, "DataBits");
        var stopBits = ReadChooseValue(content, "StopBits");
        var flowControl = ReadChooseValue(content, "FlowCtrl");
        var portAlias = ReadScriptValue(content, "PortAlias", @"[^""]*");
        var interfaceType = ReadScriptNumber(content, "IfType");
        var fifoMatch = Regex.Match(content, @"setFifo\(\s*(?<value>[01])\s*\)", RegexOptions.CultureInvariant);
        var stopBitsValue = stopBits switch
        {
            "0" => "0",
            "1" => "3",
            "2" => "4",
            _ => null
        };

        if (parity is null || token is null || baudRate is null || dataBits is null || stopBitsValue is null ||
            flowControl is null || portAlias is null || interfaceType is null || !fifoMatch.Success)
            return null;

        return new SerialSettings(
            portAlias,
            baudRate,
            dataBits,
            stopBitsValue,
            parity,
            flowControl,
            fifoMatch.Groups["value"].Value == "0" ? "1" : "0",
            interfaceType,
            token);
    }

    private static string? ReadChooseValue(string content, string field)
    {
        var match = Regex.Match(content,
            $@"choose\([""']{Regex.Escape(field)}[""']\s*,\s*(?<value>\d+)\s*\)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return match.Success ? match.Groups["value"].Value : null;
    }

    private static string? ReadScriptValue(string content, string field, string valuePattern)
    {
        var match = Regex.Match(content,
            $@"set\([""']{Regex.Escape(field)}[""']\s*,\s*[""'](?<value>{valuePattern})[""']\s*\)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return match.Success ? match.Groups["value"].Value : null;
    }

    private static string? ReadScriptNumber(string content, string field)
    {
        var match = Regex.Match(content,
            $@"set\([""']{Regex.Escape(field)}[""']\s*,\s*(?<value>\d+)\s*\)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return match.Success ? match.Groups["value"].Value : null;
    }

    private static string BuildSettingsChangeUrl(TcpOptions options, SerialSettings settings, string parity)
    {
        var query = new Dictionary<string, string>
        {
            ["PortAlias"] = settings.PortAlias,
            ["BaudRate"] = settings.BaudRate,
            ["DataBits"] = settings.DataBits,
            ["StopBits"] = settings.StopBits,
            ["Parity"] = parity,
            ["FlowCtrl"] = settings.FlowControl,
            ["FIFO"] = settings.Fifo,
            ["IfType"] = settings.InterfaceType,
            ["PortNo"] = options.PortNumber,
            ["Submit"] = "Submit",
            ["setfunc"] = "Serial",
            ["token_text"] = settings.Token
        };
        var queryString = string.Join("&", query.Select(pair =>
            $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value)}"));
        return BuildUrl(options, $"{SetPath}{queryString}");
    }

    private static string BuildUrl(TcpOptions options, string path) =>
        $"http://{options.Host}:{options.ApiPort}/{path}";

    private static string EncodePassword(string password, string challenge)
    {
        const string hex = "0123456789abcdef";
        var passwordHex = new StringBuilder(password.Length * 2);
        foreach (var character in password)
            passwordHex.Append(((int)character).ToString("x"));

        var challengeHash = Md5Hex(challenge);
        var mixedPassword = new StringBuilder(passwordHex.Length);
        for (var index = 0; index < passwordHex.Length; index++)
        {
            var passwordNibble = hex.IndexOf(passwordHex[index]);
            var challengeNibble = hex.IndexOf(challengeHash[index]);
            mixedPassword.Append(hex[passwordNibble ^ challengeNibble]);
        }

        return Md5Hex(mixedPassword.ToString());
    }

    private static string Md5Hex(string value)
    {
        using var md5 = MD5.Create();
        return Convert.ToHexString(md5.ComputeHash(Encoding.ASCII.GetBytes(value))).ToLowerInvariant();
    }

    private sealed record SerialSettings(
        string PortAlias,
        string BaudRate,
        string DataBits,
        string StopBits,
        string Parity,
        string FlowControl,
        string Fifo,
        string InterfaceType,
        string Token);
}
