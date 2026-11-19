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
        foreach (Cookie cookie in StaticCookieContainer.GetCookies(cookieUri))
            cookie.Expired = true;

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
                return false;

            var challenge = challengeMatch.Groups["challenge"].Value;
            var moxaPassword = EncodePassword(password, challenge);
            StaticCookieContainer.Add(cookieUri, new Cookie("MoxaPass", moxaPassword, "/"));

            var loginQuery = $"Password={moxaPassword}&Submit=Submit&token_text=&FakeChallenge={challenge}";
            using var loginResponse = await StaticHttpClient.GetAsync(BuildUrl(options, $"{LoginPath}?{loginQuery}"));
            loginResponse.EnsureSuccessStatusCode();

            return loginResponse.Headers.TryGetValues("Set-Cookie", out var cookies)
                && cookies.Any(cookie => cookie.TrimStart().StartsWith("ChallID=", StringComparison.OrdinalIgnoreCase));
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

    public override async Task<bool> ModifyConnect(ConnectOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.Tcp is null || string.IsNullOrWhiteSpace(options.Tcp.PortNumber))
            return false;

        if (!await TryAuthAsync(options.Tcp))
            return false;

        var settingsUrl = BuildUrl(options.Tcp,
            $"{SettingsPathV2}{Uri.EscapeDataString(options.Tcp.PortNumber)}");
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
        catch (HttpRequestException)
        {
            return false;
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }

    protected override async Task SendSettingsRequestAsync(string url, TcpOptions? options)
    {
        using var response = await StaticHttpClient.GetAsync(url);
        response.EnsureSuccessStatusCode();

        var content = await response.Content.ReadAsStringAsync();
        _rebootTokenText = ReadScriptValue(content, "token_text", "[A-Za-z0-9]{16}");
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
        var fifoMatch = Regex.Match(content, @"setFifo\(\s*(?<value>\d+)\s*\)", RegexOptions.CultureInvariant);

        if (parity is null || token is null || baudRate is null || dataBits is null || stopBits is null ||
            flowControl is null || portAlias is null || interfaceType is null || !fifoMatch.Success)
            return null;

        return new SerialSettings(
            portAlias,
            baudRate,
            dataBits,
            stopBits,
            parity,
            flowControl,
            fifoMatch.Groups["value"].Value,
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
