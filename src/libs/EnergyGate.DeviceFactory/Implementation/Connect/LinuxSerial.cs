using EnergyGate.Common.Options;
namespace EnergyGate.DeviceFactory.Implementation.Connect;

/// <summary>Подключается к последовательному порту Linux и перечисляет устройства в /dev.</summary>
public class LinuxSerial : SerialConnect
{
    public LinuxSerial(ConnectOptions? options) : base(options)
    { }

    protected override string[] GetPorts()
    {
        List<string> list = new List<string>();
       
       foreach (string text in Directory.EnumerateFiles("/dev/", "tty*"))
       {
            bool result = text.StartsWith("/dev/ttyS", StringComparison.Ordinal) || text.StartsWith("/dev/ttyr", StringComparison.Ordinal);
           if (result) list.Add(text);
       }
       
        return list.ToArray();
    }
    public override string ToString() => $"{Options?.Family} [{Options?.Serial.PortName}]";
}
