using System.IO.Ports;
namespace EnergyGate.Common.Options;

/// <summary>Параметры последовательного порта и тайминги обмена.</summary>
public class SerialPortOptions
{
    public int BaudRate { get; set; } = 9600;
    public Parity Parity {get;set;} = Parity.None;
    public StopBits StopBits { get; set; } = StopBits.One;
    public int DataBits { get; set; } = 8;
    public int WriteTimeout { get; set; } = 5000;
    public int ReadTimeout { get; set; } = 5000;
    public int ConnectAttempts { get; set; } = 1;
    public int SleepRead { get; set; } = 200;
    public int SleepConnect { get; set; } = 5000;
    public int NumberOfRetries { get; set; } =4;
}
