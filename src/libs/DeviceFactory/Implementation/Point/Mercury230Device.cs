using EnergyGate.DeviceFactory.Abstractions;
using EnergyGate.EntityFramework;
using Microsoft.Extensions.Logging;
using EnergyGate.Domen;
using System.Data;
using EnergyGate.DeviceFactory.Implementation.Base;
using EnergyGate.DeviceFactory.Implementation.Command;
using System.Threading.Tasks.Dataflow;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace EnergyGate.DeviceFactory.Implementation.Point;

public class Mercury230Device : AccPointDevice
{
    private DateTime? lastDbExec;
    private ValueTuple<byte[], DateTime>? lastPointer;
    private byte[]? lastData;
    private int? m_offset = 0;
    private bool isNewSerial;
    public Mercury230Device(AccPoint accPoint, IVirtualPortConnect? serialConnect, ILogger<IBaseDevice> logger) :
        base(accPoint, serialConnect, logger)
    { Family = PointsFamily.Mercury230; }
    protected override async Task<IEnumerable<PointDbCommandContext>> LiveDataWork(DateTime? date = null, CancellationToken token = default)
    {
        var response = new List<PointDbCommandContext>();
        ApplyAccSerialOptions();
        var init = await Init(token);
        if (init)
        {
            var operations = new Dictionary<PCommandType, (Func<byte[], ResponsePointResult>? action, bool condition)>()
            {                
                {PCommandType.CountsEnergy,( CountsEnergy,date != null) },
                {PCommandType.DisableInit,( GetStatus,true) },

            };
            foreach (var operation in operations)
            {
                if (operation.Value.condition)
                {
                    var result = await modelCommands.TryExecute(operation.Key, _virtualPortConnect, _accPoint.AddrArr, null, operation.Value.action);
                    DeviceStatus = result.Options;
                    response.AddRange(result.Data);
                }
                if (DeviceStatus.Status) continue;
                break;
            }
        }
        return response;
    }
    protected override async Task<IEnumerable<PointDbCommandContext>> HistoryDataWork(CancellationToken token = default)
    {
        ApplyAccSerialOptions();
        var result = await Init(token);
        if (result)
        {
            if (IsHistory.HasValue)
            {
                if (IsHistory.Value)
                {
                   return await DoPower(token);
                }
                else
                {
                    DeviceStatus.SetStatus(true);
                    return new List<PointDbCommandContext>(){new PointDbCommandContext(PointDbCommand.PowerHistorySproc,
                            new (string, object)[] { ("@id", _accPoint.Id) }
                    ) };
                }
            }
        }
        return new List<PointDbCommandContext?>();
    }
    private byte[]? PointerToBytes(byte[]? pointer) =>
       pointer?.Concat(new byte[] { 0x0f }).ToArray();
    public async Task<IEnumerable<PointDbCommandContext>> DoPower(CancellationToken token = default)
    {
        var operations = new Dictionary<PCommandType, (Func<byte[], ResponsePointResult>? action, Func<byte[]?, byte[]?> addCommand)>()
        {
            {PCommandType.CurrentPointer,(GetCurrentPointer,null) },
            {PCommandType.ReadFromMemory,(DataFromMemory,PointerToBytes)},

        };
        var response = new List<PointDbCommandContext>();
        var result = await modelCommands.TryExecute(PCommandType.CurrentPointer, _virtualPortConnect, _accPoint.AddrArr, null, operations[PCommandType.CurrentPointer].action, token);
        DeviceStatus = result?.Options;
        if (!DeviceStatus.Status) { return  response; }

        result = await modelCommands.TryExecute(PCommandType.ReadFromMemory, _virtualPortConnect, _accPoint.AddrArr, operations[PCommandType.ReadFromMemory].addCommand.Invoke(lastPointer?.Item1),
          operations[PCommandType.ReadFromMemory].action, token);

        DeviceStatus = result?.Options;
        if (!DeviceStatus.Status) { return response; }
        Tintegr = lastData[7];

        var _T_integr_old = 0;
        var _dateBeg = _accPoint.LastPowerDate?.AddMinutes((double)(Tintegr + (Tintegr == _T_integr_old || _T_integr_old == 0 ? Tintegr : _T_integr_old)));
        DateTime? m_arxDate;
        //Проверяем дату первой записи
        try
        {
            var data = lastData.Skip(2).Take(5).Select(p => Convert.ToInt16(p.ToString("X"))).ToArray();
            m_arxDate = new DateTime(2000 + data[4], data[3], data[2], data[0], data[1], 0);
        }
        catch (Exception ex)
        {
            return response;
        }
        //  если запись существует и совпадает дата расчетная с датой архива или данные уже в архиве есть, то возврат
        if (m_arxDate.Equals(lastPointer?.Item2) || _dateBeg > lastPointer?.Item2)
        {
            return response;
        }

        //расчет смещения для _dateBeg кол-во часовых записей
        {
            var _offset = (int?)((TimeSpan)(lastPointer?.Item2 - _dateBeg)).TotalMinutes / Tintegr;
            _offset = m_offset - _offset;
            // это уже адрес для первой записи профиля
            {
                var lastAddr = _offset * 0x10;
                if (_offset < 0)
                {
                    lastAddr = (MemSize + 1 + _offset) * 0x10;
                }
                byte first = 0x03;
                if (lastAddr / 0x10 > 0xfff)
                {
                    first = (byte)(0x80 + (int)lastPointer?.Item1[0]);
                }
                var tmp = new byte[] { first, (byte)(lastAddr / 256), (byte)(lastAddr % 256) };
                Array.Copy(tmp, lastPointer?.Item1, 3);
            }
        }

        //начало цикла
        var lastDate = _dateBeg;
        var isBad = false;
        while (lastDate <= lastPointer?.Item2)
        {
            // если пустая дата, то счетчик был выключен
            result = await modelCommands.TryExecute(PCommandType.ReadFromMemory, _virtualPortConnect, _accPoint.AddrArr, operations[PCommandType.ReadFromMemory].addCommand.Invoke(lastPointer?.Item1),
            operations[PCommandType.ReadFromMemory].action, token);

            if (lastData.Skip(1).Take(6).Select(p => (int)p).Sum().Equals(0))
            {
                // данные будут нулевые
                m_arxDate = lastDate;
            }
            else
            {
                try
                {
                    var data = lastData.Skip(2).Take(5).Select(p => Convert.ToInt16(p.ToString("X"))).ToArray();
                    m_arxDate = new DateTime(2000 + data[4], data[3], data[2], data[0], data[1], 0);
                }
                catch (Exception ex)
                {
                    Console.WriteLine(ex.Message);
                }
                //  если запись существует и совпадает дата расчетная с датой архива 
                if (m_arxDate == lastDate)
                {
                    // признак неполного среза                  
                    var powerData = ((Mercury230Commands?)modelCommands)?.ConvertBytesToPowerData(lastData, Kt, ConstAcc ?? 1, Tintegr ?? 60);
                    response.Add(new PointDbCommandContext(PointDbCommand.InsertPower,
                      new (string, object)[]
                      {
                            ("@date", lastDate?.AddMinutes((double)-Tintegr)),
                            ("@data0", powerData .Value.Item1[0]),
                            ("@data1", powerData .Value.Item1[1]),
                            ("@data2", powerData .Value.Item1[2]),
                            ("@data3", powerData .Value.Item1[3]),
                            ("@id", _accPoint.Id),
                            ("@pi", Tintegr),
                            ("@bad", powerData .Value.Item2 ? "Y" : "N")
                      }));
                    isBad = powerData.Value.Item2;
                    DeviceStatus = new(true, $"{nameof(PCommandType.ReadFromMemory)}: Date {lastDate} Ap {powerData.Value.Item1[0]} An {powerData.Value.Item1[1]} Rp {powerData.Value.Item1[2]} Rp {powerData.Value.Item1[3]}");
                }
            }
            if (DeviceStatus.Status && !isBad)
            {
                lastDate = lastDate?.AddMinutes((double)Tintegr);
                GetNewAddress();
                continue;
            }
            break;
        }
        return response;
    }
    public ResponsePointResult DataFromMemory(byte[]? buffer)
    {
        lastData = ((Mercury230Commands?)modelCommands)?.ConvertBytesToMemoryData(buffer);
        return new ResponsePointResult() { Options = new(true, $"{nameof(PCommandType.ReadFromMemory)}: Addr {Convert.ToHexString(lastPointer?.Item1)} Buffer {Convert.ToHexString(buffer)} Array {Convert.ToHexString(lastData)}") };
    }
    private void GetNewAddress()
    {
        var lastAddr = BytesToAddress(lastPointer?.Item1.Skip(1).ToArray()) * 0x10 + 0x10;
        if (lastAddr > MemSize * 0x10)
        {
            lastAddr = 0;
        }// переполнение
        Array.Copy(new byte[] { 0x03, (byte)(lastAddr / 256), (byte)(lastAddr % 256) }, lastPointer?.Item1, 3);
       
        if (lastAddr / 0x10 > 0xfff)
        {
            lastPointer?.Item1.SetValue((byte)(0x80 + (int)lastPointer?.Item1[0]), 0);
        }
    }
    public ResponsePointResult GetCurrentPointer(byte[]? buffer)
    {
        lastPointer = ((Mercury230Commands?)modelCommands)?.ConvertBytesToCurrentPointer(buffer?.Skip(1).ToArray());
        // 17 бит адреса + признак памяти 3       
        lastPointer?.Item1.SetValue(0x03, 0);
        m_offset = BytesToAddress(lastPointer?.Item1.Skip(1).ToArray());
        if (m_offset > 0xfff)
        {
            lastPointer?.Item1.SetValue((byte)(0x80 + (int)lastPointer?.Item1[0]), 0);
        }
        {
            var lastAddr = BytesToAddress(lastPointer?.Item1.Skip(1).ToArray()) * 0x10; // последний записанный адрес
            lastPointer?.Item1.SetValue((byte)(lastAddr / 256), 1);
            lastPointer?.Item1.SetValue((byte)(lastAddr % 256), 2);
        }
        return new ResponsePointResult() { Options = new(true, $"{nameof(PCommandType.CurrentPointer)}: Addr {Convert.ToHexString(lastPointer?.Item1)}") };
    }

    public async ValueTask<bool> Init(CancellationToken token = default)
    {
        var operations = new Dictionary<PCommandType, (Func<byte[], ResponsePointResult>? action, byte[]? addCommand)>()
        {
            { PCommandType.GetStatus,new(GetStatus,null) },
            { PCommandType.SetPassword,new(null, _accPoint?.GetPassword()) },
            { PCommandType.VariantIspoln,new(VariantIspoln, null)},
            { PCommandType.KoeTransform, new(KoeTransform, null)},
        };
        foreach (var operation in operations)
        {
            if (operation.Key.Equals(PCommandType.KoeTransform) && _accPoint.K_use_db)
            {
                Ktu = _accPoint.Ktu;
                Kti = _accPoint.Kti;
                DeviceStatus.Status = true;
            }
            else
            {
                var result = await modelCommands.TryExecute(operation.Key, _virtualPortConnect, _accPoint.AddrArr, operation.Value.addCommand, operation.Value.action, token);
                DeviceStatus = result.Options;
            }
            if (DeviceStatus.Status)
            {
                if (operation.Key.Equals(PCommandType.VariantIspoln))
                {
                    if (isNewSerial)
                    {
                        continue;
                    }
                    break;
                }
                continue;
            }
            break;
        }
        return DeviceStatus.Status;
    }
   
    public ResponsePointResult GetStatus(byte[]? buffer) =>
           new ResponsePointResult() { Options = new(buffer?[1] == 0) };

    public ResponsePointResult VariantIspoln(byte[]? buffer)
    {      
        var serNumber = ((Mercury230Commands?)modelCommands)?.ConvertBytesToSerialNumber(buffer?.Skip(1).Take(4).ToArray());
        var response = new ResponsePointResult() { Options = new(true, $"{nameof(PCommandType.GetSerialNumber)}: SerialNumber {serNumber}") };  
        isNewSerial = !serNumber.Equals(SerialNumber);
        if (isNewSerial)
        {
            SerialNumber = serNumber;
            var data = ((Mercury230Commands?)modelCommands)?.ConvertBytesToVariantIspoln(buffer?.Skip(11).Take(6).ToArray());
            VarIspoln = data[0];
            ConstAcc = data[1] ?? 1000;
            IsHistory = data[2] == 1;
            response.Options.Message = $"{nameof(PCommandType.VariantIspoln)}:SerialNumber {SerialNumber} VariantIspoln [{VarIspoln}] ConstAcc [{ConstAcc}] historyFlag [{IsHistory}]";
        } 
        return response;
    }
    public ResponsePointResult KoeTransform(byte[]? buffer)
    {
        var koeTransform = ((Mercury230Commands?)modelCommands)?.ConvertBytesToKoeTransform(buffer);
        var response = new ResponsePointResult();
        if (koeTransform is null) return response;
        
        Ktu = koeTransform[0];
        Kti = koeTransform[1];
        response.Options.SetStatus(true, $"{_accPoint} {nameof(PCommandType.KoeTransform)}:Ktu {koeTransform?[0]} Kti {koeTransform?[1]}");
        return response;
    }
    public ResponsePointResult CountsEnergy(byte[]? buffer)
    {
        var convertBytes = new TransformBlock<(byte[] buffer, double kt), double[]>(values =>
        {
            var result = new double[4] { double.MinValue, double.MinValue, double.MinValue, double.MinValue };
            for (int i = 0; i < 4; i++)
            {
                var out1 = (uint)(values.buffer[i * 4 + 1] * 256 * 256 + values.buffer[i * 4 + 2] * 256 * 256 * 256 + values.buffer[i * 4 + 3] + values.buffer[i * 4 + 4] * 256);
                if (out1 == 0xFFFFFFFF)
                {
                    result[i] = 0;
                }
                else
                {
                    result[i] = (values.buffer[i * 4 + 1] * 256 * 256 + values.buffer[i * 4 + 2] * 256 * 256 * 256 + values.buffer[i * 4 + 3] + values.buffer[i * 4 + 4] * 256) * values.kt / 1000;
                }
            }
            return result;
        });
        var formData = new JoinBlock<DateTime?, double[] , int>();
        var dataToQueries = new TransformBlock<Tuple<DateTime?, double[], int>, ResponsePointResult>(values =>
        {
            var result = new ResponsePointResult();
            if (values.Item1 is null) return result;
            if (values.Item2.Contains(double.MinValue))
            {
                result.Data?.Add(new PointDbCommandContext(
                    PointDbCommand.InsertErrors,
                    new (string, object)[]
                    {
                        ("@date", values.Item1),
                        ("@message", $"'{GetType().Name} addr {values.Item3} Нет ответа счетчика"),
                        ("@id", values.Item3)
                    })
                );
            }
            else
            {
                result.Options.Status = true;
                result.Data?.Add(new PointDbCommandContext(
                    PointDbCommand.InsertEnergy,
                  new (string, object)[]
                  {
                    ("@date",values.Item1),
                    ("@data0", values.Item2[0]),
                    ("@data1", values.Item2[1]),
                    ("@data2", values.Item2[2]),
                    ("@data3", values.Item2[3]),
                    ("@id", values.Item3)
                  }));
                result.Data?.Add(new PointDbCommandContext(PointDbCommand.PowerHistorySproc,
                   new (string, object)[] { ("@id", values.Item3) }));
            }
            return result;
        });
        convertBytes.LinkTo(formData.Target2);
        formData.LinkTo(dataToQueries);

        formData.Target3.Post(_accPoint.Id);
        formData.Target1.Post(GetDate());
        convertBytes.Post((buffer, Kt * (ConstAcc ?? 1)));
        convertBytes.Complete();
        dataToQueries.Completion.Wait();
        return dataToQueries.Receive();
    }
    public DateTime? GetDate()
    {
        var result = DateTime.Now;
        if (result.Minute >= 53 && result.Minute <= 59)
        {
            if (lastDbExec is null || !lastDbExec.Value.Hour.Equals(result.Hour))
            {
                lastDbExec = result;
                return new DateTime(result.Year, result.Month, result.Day, result.Hour, 56, 0);
            }
        }
        return null;
    }
}
