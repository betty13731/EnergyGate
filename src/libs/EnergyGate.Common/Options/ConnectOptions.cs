using System.IO.Ports;
using EnergyGate.Common.Enums;
namespace EnergyGate.Common.Options;

/// <summary>Параметры подключения и повторов обмена с устройством.</summary>
public class ConnectOptions
{
    public SerialOptions Serial { get; set; } = new SerialOptions();
    public TcpOptions Tcp { get; set; } = new TcpOptions();
    public int WriteTimeout { get; set; } = 5000;
    public int ReadTimeout { get; set; } = 5000;
    public int ConnectAttempts { get; set; } = 1;
    public int SleepRead { get; set; } = 200;
    public int SleepConnect { get; set; } = 5000;
    public int NumberOfRetries { get; set; } = 4;
    public ConnectFamily Family { get; set; } = ConnectFamily.Serial;
}

/// <summary>Параметры последовательного соединения.</summary>
public class SerialOptions
{
    public string PortName { get; set; } = "COM1";
    public int BaudRate { get; set; } = 9600;
    public Parity Parity {get;set;} = Parity.None;
    public StopBits StopBits { get; set; } = StopBits.One;
    public int DataBits { get; set; } = 8;
}

/// <summary>Параметры TCP-соединения с портом устройства.</summary>
public class TcpOptions
{
    public string Host { get; set; } = "127.0.0.1";
    public string Port { get; set; } = "5000";
    public string CheckPort { get; set; } = "966";
    public string ApiUser { get; set; }
    
    public string ApiPassHashed { get; set; }
    public string ApiPort { get; set; } = string.Empty;
    public string PortNumber { get; set; }
}
