using EnergyGate.Common.Options;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace EnergyGate.DeviceFactory.Implementation.Helper;

/// <summary>Implements the Moxa web login and serial configuration flow captured from the device.</summary>
public class MoxaHelper1 : MoxaHelper
{
    private const string LoginPath = "home.htm";
    private const string SerialSettingsPath = "serial.htm?Port=";
    private const string RebootPath = "09Set.htm?token_text=";
    private string? _rebootTokenText;

    public MoxaHelper1()
    {
        SettingsPath = SerialSettingsPath;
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
            var loginUrl = BuildUrl(options, LoginPath);
            using var challengeResponse = await StaticHttpClient.GetAsync(loginUrl);
            challengeResponse.EnsureSuccessStatusCode();

            var loginPage = await challengeResponse.Content.ReadAsStringAsync();
            var challengeMatch = Regex.Match(loginPage,
                @"set\([""']FakeChallenge[""']\s*,\s*[""'](?<challenge>[0-9a-fA-F]{64})[""']\)",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (!challengeMatch.Success)
                return false;

            var challenge = challengeMatch.Groups["challenge"].Value;
            var encryptedPassword = EncodePassword(password, challenge);
            var authUrl = BuildUrl(options,
                $"{LoginPath}?Submit=Submit&token_text=&FakeChallenge={Uri.EscapeDataString(challenge)}&EncPasswd={Uri.EscapeDataString(encryptedPassword)}");

            using var authResponse = await StaticHttpClient.GetAsync(authUrl);
            authResponse.EnsureSuccessStatusCode();

            return authResponse.Headers.TryGetValues("Set-Cookie", out var cookies)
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

    protected override async Task SendSettingsRequestAsync(string url, TcpOptions? options)
    {
        StaticHttpClient.DefaultRequestHeaders.Remove("Accept");
        StaticHttpClient.DefaultRequestHeaders.Add("Accept", "text/html");

        using var response = await StaticHttpClient.GetAsync(url);
        response.EnsureSuccessStatusCode();
        var content = await response.Content.ReadAsStringAsync();
        var tokenMatch = Regex.Match(content,
            @"set\([""']token_text[""']\s*,\s*[""'](?<token>[A-Za-z0-9]{16})[""']\)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (!tokenMatch.Success)
            throw new InvalidDataException("Moxa settings response did not contain the reboot token.");

        _rebootTokenText = tokenMatch.Groups["token"].Value;
    }

    protected override string BuildRebootUrl(TcpOptions options)
    {
        if (string.IsNullOrEmpty(_rebootTokenText))
            throw new InvalidOperationException("Moxa reboot token is not available.");

        return BuildUrl(options, $"{RebootPath}{Uri.EscapeDataString(_rebootTokenText)}");
    }

    private static string BuildUrl(TcpOptions options, string path) =>
        $"http://{options.Host}:{options.ApiPort}/{path}";

    private static string EncodePassword(string password, string challenge)
    {
        var passwordHex = new StringBuilder(password.Length * 2);
        foreach (var character in password)
            passwordHex.Append(((int)character).ToString("x"));

        var challengeHash = Md5Hex(challenge);
        var mixedPassword = new StringBuilder(passwordHex.Length);
        for (var index = 0; index < passwordHex.Length; index++)
        {
            var passwordNibble = Convert.ToInt32(passwordHex[index].ToString(), 16);
            var challengeNibble = Convert.ToInt32(challengeHash[index].ToString(), 16);
            mixedPassword.Append((passwordNibble ^ challengeNibble).ToString("x"));
        }

        return Md5Hex(mixedPassword.ToString());
    }

    private static string Md5Hex(string value)
    {
        using var md5 = MD5.Create();
        return Convert.ToHexString(md5.ComputeHash(Encoding.ASCII.GetBytes(value))).ToLowerInvariant();
    }
}