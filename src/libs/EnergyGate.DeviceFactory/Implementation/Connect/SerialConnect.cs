using EnergyGate.Common.Enums;
using EnergyGate.Common.Options;
using EnergyGate.DeviceFactory.Abstractions.Base;
using EnergyGate.Exceptions;
using System.IO.Ports;

namespace EnergyGate.DeviceFactory.Implementation.Connect;
//win connect
/// <summary>Реализует обмен с прибором через последовательный порт.</summary>
public class SerialConnect : VirtualPortConnect
{
    private SerialPort? serialPort;

    public SerialConnect(ConnectOptions? options) : base(options)
     =>  serialPort = (_connectOptions?.Serial.PortName is null) ? null : new SerialPort(_connectOptions.Serial.PortName);
    
    public override async Task Connect()
    {
        if (serialPort is null) return;
        var tryConnect = 0;
        while (tryConnect < _connectOptions?.ConnectAttempts)
        {
            if (serialPort.IsOpen) break;
            try
            {
                serialPort.BaudRate = _connectOptions.Serial.BaudRate;
                serialPort.Parity = _connectOptions.Serial.Parity;
                serialPort.StopBits = _connectOptions.Serial.StopBits;
                serialPort.DataBits = _connectOptions.Serial.DataBits;
                serialPort.WriteTimeout = _connectOptions.WriteTimeout;
                serialPort.ReadTimeout = _connectOptions.ReadTimeout;

                serialPort.Open();
                tryConnect = 0;
            }
            catch (Exception e)
            {
                UnitStatus.Change(null, $"Connect() ошибка #{tryConnect} {e.Message}");
                tryConnect++;
                await Task.Delay(_connectOptions.SleepConnect);
                Disconnect();
                continue;
            }
        }
        if (tryConnect >= _connectOptions?.ConnectAttempts)
        {
            Disconnect();
            throw new ReadException(UnitStatus.Message);
        }
    }

    public override void Disconnect() => serialPort?.Close();

    public override async Task<Status> CheckStatus()
    {
        string[] array = GetPorts();
        foreach (string str in array)
        {
            Console.WriteLine("GetSerialPorts(): " + str);
        }

        var result = array.Count(p => p.EndsWith(_connectOptions.Serial.PortName)) > 0;

        if (result)
            UnitStatus.Change(Status.Found, "SerialPort Found");
        else
            UnitStatus.Change(Status.NotFound, "SerialPort NotFound");
        return UnitStatus.ObjStatus;
    }

    protected override async Task PerformReadWrite(byte[]? writeBuffer, int bytesToRead, CancellationToken? token)
    {
        token?.ThrowIfCancellationRequested();

        serialPort?.Write(writeBuffer, 0, writeBuffer?.Length ?? 0);
        await Task.Delay(_connectOptions?.SleepRead ?? 200, token ?? CancellationToken.None);
        serialPort?.Read(readBuffer, 0, bytesToRead);
    }
    protected override  string[] GetPorts() => SerialPort.GetPortNames();
    public override string ToString() => $"{Options?.Family}";
}
