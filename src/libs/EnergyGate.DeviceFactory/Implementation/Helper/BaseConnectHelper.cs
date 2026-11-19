using EnergyGate.Common.Options;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using System.IO.Ports;
using System.Net.Http.Headers;

namespace EnergyGate.DeviceFactory.Implementation.Helper;

/// <summary>
/// Base class for device connection helpers that implement IConnectHelper interface.
/// Contains common functionality for parity conversion and HTTP authentication.
/// </summary>
public abstract class BaseConnectHelper : IConnectHelper
{
    protected string ParityIndicator = "parity";
    protected string SettingsPath = "settings";
    protected Parity? _currentParity;

    /// <summary>
    /// Modifies the connection settings for the device.
    /// This is the main entry point for connection parameter adjustment.
    /// </summary>
    /// <param name="options">Connection options containing TCP and serial parameters</param>
    /// <returns>True if the modification was successful, false otherwise</returns>
    public abstract Task<bool> ModifyConnect(Common.Options.ConnectOptions options);

    public abstract Task<bool> TryAuthAsync(TcpOptions? options = null);

    /// <summary>
    /// Converts a Parity enum value to its device-specific representation.
    /// This method should be overridden in derived classes for device-specific formatting.
    /// </summary>
    /// <param name="parity">The Parity enum value</param>
    /// <returns>The device-specific representation of the parity setting</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when parity value is unknown</exception>
    protected virtual string MapParityToValue(Parity parity)
    {
        // Default implementation using numeric values
        return parity switch
        {
            Parity.None => "1",
            Parity.Odd => "2",
            Parity.Even => "3",
            Parity.Mark => "4",
            Parity.Space => "5",
            _ => throw new ArgumentOutOfRangeException(nameof(parity), $"Unknown parity value: {parity}"),
        };
    }

    /// <summary>
    /// Converts a device-specific parity value to its Parity enum representation.
    /// This method should be overridden in derived classes for device-specific formats.
    /// </summary>
    /// <param name="value">The device-specific parity value</param>
    /// <returns>The corresponding Parity enum value</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when parity value is unknown</exception>
    protected virtual Parity MapParityValueToEnum(string value)
    {
        // Default implementation using numeric string values
        return value switch
        {
            "1" => Parity.None,
            "2" => Parity.Odd,
            "3" => Parity.Even,
            "4" => Parity.Mark,
            "5" => Parity.Space,
            _ => throw new ArgumentOutOfRangeException($"Unknown parity value: {value}"),
        };
    }

    /// <summary>
    /// Creates a Basic Authentication header for HTTP requests.
    /// </summary>
    /// <param name="apiUser">The username for authentication</param>
    /// <param name="apiPassword">The password for authentication</param>
    /// <returns>An AuthenticationHeaderValue configured for Basic auth</returns>
    protected static AuthenticationHeaderValue CreateBasicAuthHeader(string apiUser, string apiPassword)
    {
        var credentials = $"{apiUser}:{apiPassword}";
        var encoded = Convert.ToBase64String(System.Text.Encoding.ASCII.GetBytes(credentials));
        return new AuthenticationHeaderValue("Basic", encoded);
    }

    /// <summary>
    /// Creates a new HttpClient configured for Basic Authentication.
    /// </summary>
    /// <param name="apiUser">The username for authentication</param>
    /// <param name="apiPassword">The password for authentication</param>
    /// <returns>A configured HttpClient instance</returns>
    protected static HttpClient CreateHttpClient(string apiUser, string apiPassword)
    {
        var client = new HttpClient();
        client.DefaultRequestHeaders.Authorization = CreateBasicAuthHeader(apiUser, apiPassword);
        return client;
    }
}
