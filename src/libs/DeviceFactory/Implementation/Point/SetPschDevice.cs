using EnergyGate.DeviceFactory.Abstractions;
using EnergyGate.EntityFramework;
using Microsoft.Extensions.Logging;
using EnergyGate.Domen;
using System.Data;
using EnergyGate.DeviceFactory.Implementation.Command;
using System.Threading.Tasks.Dataflow;

namespace EnergyGate.DeviceFactory.Implementation.Point;

public class SetPschDevice : AccPointDevice
{
    private DateTime? lastDbExec;
    private ValueTuple<byte[], DateTime>? lastPointer;
    private byte[]? lastData;
    private bool isNewSerial;
    public SetPschDevice(AccPoint accPoint, IVirtualPortConnect? serialConnect, ILogger<IBaseDevice> logger) :
        base(accPoint, serialConnect, logger)
    {
        IsHistory = true;
        Family = PointsFamily.SetPsh;
    }
  
    protected override async Task<IEnumerable<PointDbCommandContext>> LiveDataWork(DateTime? date = null,CancellationToken token = default)
    {
        var operations = new Dictionary<PCommandType, Func<byte[], ResponsePointResult>?>();
        if (_accPoint.IsInstantValues) operations.Add(PCommandType.InstantEnergy, EnergyInstant);
        if (date != null) operations.Add(PCommandType.CountsEnergy, CountsEnergy);
        
        var response = new List<PointDbCommandContext>();
        if (operations.Count==0) return response;
        ApplyAccSerialOptions();
        var init = await Init(token);
        if (init)
        {           
            foreach (var operation in operations)
            {
                var result = await modelCommands.TryExecute(operation.Key, _virtualPortConnect, _accPoint.AddrArr, null, operation.Value,token);
                DeviceStatus = result.Options;
                response.AddRange(result.Data);
                if (DeviceStatus.Status) continue;
                break;
            }
        }
        return response;
    }
    protected override void ApplyAccSerialOptions()
    {      
        _virtualPortConnect.Options.ReadTimeout = 1500;
        _virtualPortConnect.Options.WriteTimeout = 1500;
        _virtualPortConnect.Options.Parity = _accPoint.Parity;
        _virtualPortConnect.Options.SleepRead = 150;
    }
    protected override async Task<IEnumerable<PointDbCommandContext>> HistoryDataWork(CancellationToken token = default)
    {
        ApplyAccSerialOptions();
        var result = await Init(token);
        if (result)         
        {
            if (IsHistory.HasValue && IsHistory.Value)
            {
                return await DoPower(token);
            }
        }
        return new List<PointDbCommandContext>();
    }
    private byte[]? PointerToBytes (byte[]? pointer) =>
         pointer?.Concat(new byte[] { 0x08 }).ToArray();
        
    public async Task<IEnumerable<PointDbCommandContext>> DoPower(CancellationToken token = default)
    {      
        var operations = new Dictionary<PCommandType, (Func<byte[], ResponsePointResult>? action, Func<byte[]?, byte[]?> addCommand)>()
        {
            {PCommandType.CurrentPointer,(GetCurrentPointer,null) },
            {PCommandType.ReadFromMemory,(DataFromMemory,PointerToBytes)},

        };
        var response = new List<PointDbCommandContext>();
        var result = await modelCommands.TryExecute(PCommandType.CurrentPointer, _virtualPortConnect, _accPoint.AddrArr, null, operations[PCommandType.CurrentPointer].action,token);

        if (_accPoint.LastPowerDate is null || _accPoint.LastPowerDate > lastPointer?.Item2) return response;
        result = await modelCommands.TryExecute(PCommandType.ReadFromMemory, _virtualPortConnect, _accPoint.AddrArr, operations[PCommandType.ReadFromMemory].addCommand.Invoke(lastPointer?.Item1),
            operations[PCommandType.ReadFromMemory].action,token);

        while (lastData?.Take(6).Select(p => (int)p).ToArray().Sum() != lastData?[6] | lastData?[6] == 0)
        {
            GetNewAddress();
            result = await modelCommands.TryExecute(PCommandType.ReadFromMemory, _virtualPortConnect, _accPoint.AddrArr, operations[PCommandType.ReadFromMemory].addCommand.Invoke(lastPointer?.Item1),
              operations[PCommandType.ReadFromMemory].action, token);
        }
        //do {
        //    result = TryExecute(PCommandType.ReadFromMemory, DataFromMemory, lastPointer?.Item1.Concat(new byte[] { 0x08 }).ToArray());
        //    if (lastData?.Take(6).Select(p => (int)p).ToArray().Sum() != lastData?[6] | lastData?[6] == 0) {
        //        GetNewAddress();
        //        continue;
        //    }
        //    break;
        //}
        //while (true);
        var lastDate = lastPointer?.Item2;
        try
        {
            var data = lastData?.Take(4).Select(p => Convert.ToInt16(p.ToString("X"))).ToArray();
            lastDate = new DateTime(2000 + data[3], data[2], data[1], data[0], 0, 0, 0);
        }
        catch (Exception ex)
        {
        }
        var dt = lastDate;
        var nullrec = 0;

        while (lastDate > _accPoint.LastPowerDate?.AddMinutes((double)Tintegr) && dt > _accPoint.LastPowerDate?.AddMinutes((double)Tintegr * 2) && nullrec <= 100)
        {
            GetNewAddress();
            result = await modelCommands.TryExecute(PCommandType.ReadFromMemory, _virtualPortConnect, _accPoint.AddrArr, operations[PCommandType.ReadFromMemory].addCommand.Invoke(lastPointer?.Item1),
            operations[PCommandType.ReadFromMemory].action, token);

            if (lastData.Take(6).Select(p => (int)p).Sum().Equals(lastData[6]) && !lastData[6].Equals(0) && !lastData[1].Equals(0) && !lastData[2].Equals(0))
            {
                try
                {
                    var data = lastData?.Take(4).Select(p => Convert.ToInt16(p.ToString("X"))).ToArray();
                    lastDate = new DateTime(2000 + data[3], data[2], data[1], data[0], 0, 0, 0);
                    nullrec = 0;
                }
                catch (Exception ex)
                {
                    DeviceStatus = new(false,$"{nameof(PCommandType.ReadFromMemory)}: Addr {Convert.ToHexString(lastPointer?.Item1)} Array {Convert.ToHexString(lastData)}");
                }
                continue;
            }
            nullrec++;
        }
        if (nullrec > 100) return response;
        GetNewAddress(true);

        while (lastDate < lastPointer?.Item2.AddHours(-1))
        {
            result = await modelCommands.TryExecute(PCommandType.ReadFromMemory, _virtualPortConnect, _accPoint.AddrArr, operations[PCommandType.ReadFromMemory].addCommand.Invoke(lastPointer?.Item1),
            operations[PCommandType.ReadFromMemory].action, token);
            DeviceStatus = result.Options;
            if (!DeviceStatus.Status) break;

            if (lastData.Take(6).Select(p => (int)p).Sum().Equals(lastData[6]) &&
               !lastData.Take(7).Select(p => (int)p).Sum().Equals(0) && !lastData[1].Equals(0) && !lastData[2].Equals(0)) // Заголовок
            {
                var bytesToHex = lastData.Take(4).Select(p => Convert.ToInt16(p.ToString("X"))).ToArray();
                dt = new DateTime(2000 + bytesToHex[3], bytesToHex[2], bytesToHex[1], bytesToHex[0], 0, 0);

                if (dt.Equals(lastDate))
                { 
                    GetNewAddress(true);
                    continue;
                }
                
                while (lastDate < dt)
                {
                     response.Add(new PointDbCommandContext(PointDbCommand.InsertPower,
                     new (string, object)[]
                         {
                                ("@date", lastDate),
                                ("@data0", 0.000000001),
                                ("@data1", 0.000000001),
                                ("@data2", 0.000000001),
                                ("@data3", 0.000000001),
                                ("@id", _accPoint.Id),
                                ("@pi", Tintegr),
                                ("@bad", "Y")
                         }));
                     lastDate = lastDate?.AddMinutes((double)Tintegr);
                }
                GetNewAddress(true); continue;
            }
            if (lastDate > _accPoint.LastPowerDate)
            {
                var powerData = ((SetPschCommands?)modelCommands)?.ConvertBytesToPowerData(lastData, Kt, ConstAcc ?? 1, Tintegr ?? 60);
                response.Add(new PointDbCommandContext(PointDbCommand.InsertPower,
                         new (string, object)[]
                         {
                                ("@date", lastDate),
                                ("@data0", powerData.Value.Item1[0]),
                                ("@data1", powerData.Value.Item1[1]),
                                ("@data2", powerData.Value.Item1[2]),
                                ("@data3", powerData.Value.Item1[3]),
                                ("@id", _accPoint.Id),
                                ("@pi", Tintegr),
                                ("@bad", powerData.Value.Item2 ? "Y" : "N")
                         }));
                DeviceStatus = new(true, $"{nameof(PCommandType.ReadFromMemory)}: Date {lastDate} Ap {powerData.Value.Item1[0]} An {powerData.Value.Item1[1]} Rp {powerData.Value.Item1[2]} Rp {powerData.Value.Item1[3]}");
            }
            lastDate = lastDate?.AddMinutes((double)Tintegr);
            GetNewAddress(true);
        }
        return response;
    }

    private void GetNewAddress(bool direct = false)
    {
        var delta = direct ? 8 : -8;
        var lastAddr = BytesToAddress(lastPointer?.Item1) + delta;
        var maxAddr = MemSize * 8 - (MemSize + 1) % (1 + 60 / Tintegr) * 8;
        if (direct)
        {
            if (lastAddr > maxAddr)
            {
                lastAddr = 0;
            }
        }
        else if (lastAddr < 0)
        {
            lastAddr = maxAddr;
        }
        lastPointer?.Item1.SetValue((byte)(lastAddr / 256), 0);
        lastPointer?.Item1.SetValue((byte)(lastAddr % 256), 1);
    }
 
    public async ValueTask<bool> Init(CancellationToken token = default)
    {
        var operations = new Dictionary<PCommandType,(Func<byte[], ResponsePointResult>? action, byte[]? addCommand)>()
        {
            { PCommandType.GetStatus,new(GetStatus,null) },
            { PCommandType.SetPassword,new(null, _accPoint?.GetPassword()) },
            { PCommandType.GetSerialNumber,new(GetSerialNumber, null)},
            { PCommandType.KoeTransform, new(KoeTransform, null)},
            { PCommandType.VariantIspoln,new(VariantIspoln, null)},
            { PCommandType.TimeIntegr, new(TimeIntegr, null)},
            { PCommandType.DeviceDate,new(DeviceDate, null)}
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
                var result = await modelCommands.TryExecute(operation.Key,_virtualPortConnect,_accPoint.AddrArr,operation.Value.addCommand, operation.Value.action,token);
                DeviceStatus = result.Options;
            }
            if (DeviceStatus.Status)
            {
                if (operation.Key.Equals(PCommandType.GetSerialNumber))
                {
                    if (isNewSerial) continue;
                    else break;
                }   
                continue;
            }
            break;
        }
        return DeviceStatus.Status;
        //var result  = await TryExecute(modelCommands?.Commands[PCommandType.GetStatus], GetStatus, token,null);
        //DeviceStatus = result?.Options;
        //if (DeviceStatus.Status)
        //{
        //    result = await TryExecute(modelCommands?.Commands[PCommandType.SetPassword], null,token, _accPoint.GetPassword());
        //    if (DeviceStatus.Status)
        //    {
        //        result = await TryExecute(modelCommands?.Commands[PCommandType.GetSerialNumber], GetSerialNumber, token, null);
        //        if (DeviceStatus.Status && isNewSerial)
        //        {
        //            if (_accPoint.K_use_db)
        //            {
        //                Ktu = _accPoint.Ktu;
        //                Kti = _accPoint.Kti;
        //            }
        //            else
        //            {
        //                result = await TryExecute(modelCommands?.Commands[PCommandType.KoeTransform], KoeTransform, token, null);
        //            }
        //            if (DeviceStatus.Status)
        //            {
        //                result = await TryExecute(modelCommands?.Commands[PCommandType.VariantIspoln], VariantIspoln, token, null);
        //                if (DeviceStatus.Status)
        //                {
        //                    result = await TryExecute(modelCommands?.Commands[PCommandType.TimeIntegr], TimeIntegr, token, null);
        //                    if (DeviceStatus.Status)
        //                    {
        //                        result = await TryExecute(modelCommands?.Commands[PCommandType.DeviceDate], DeviceDate, token, null);
        //                    }
        //                }
        //            }
        //        }
        //    }
        //}
        //return DeviceStatus.Status;
    }
    public ResponsePointResult GetStatus(byte[]? buffer) =>
        new ResponsePointResult() { Options = new(buffer?[1] == 0,"Status from device") };
    
    public ResponsePointResult GetSerialNumber(byte[]? buffer)
    {
        var serNumber = ((SetPschCommands?)modelCommands)?.ConvertBytesToSerialNumber(buffer?.Skip(1).Take(4).ToArray());
        var response = new ResponsePointResult() { Options = new(true, $"{nameof(PCommandType.GetSerialNumber)}:{serNumber}")};
        isNewSerial = !serNumber.Equals(SerialNumber);
        if (isNewSerial) SerialNumber = serNumber;
        return response;
    }
    public ResponsePointResult GetCurrentPointer(byte[]? buffer)
    {
        lastPointer = ((SetPschCommands?)modelCommands)?.ConvertBytesToCurrentPointer(buffer?.Skip(1).ToArray());
        {
            var lastAddr = BytesToAddress(lastPointer?.Item1) - 8; // последний записанный адрес
            lastPointer?.Item1.SetValue((byte)(lastAddr / 256), 0);
            lastPointer?.Item1.SetValue((byte)(lastAddr % 256), 1);
        }
        return new ResponsePointResult() { Options = new(true, $"{nameof(PCommandType.CurrentPointer)}: Addr {Convert.ToHexString(lastPointer?.Item1)}") };
    }
    public ResponsePointResult DataFromMemory(byte[]? buffer)
    {
        lastData = ((SetPschCommands?)modelCommands)?.ConvertBytesToMemoryData(buffer);
        return new ResponsePointResult() { Options = new(true, $"{nameof(PCommandType.ReadFromMemory)}: Addr {Convert.ToHexString(lastPointer?.Item1)} Buffer {Convert.ToHexString(buffer)} Array {Convert.ToHexString(lastData)}")};
    }
   
    public ResponsePointResult TimeIntegr(byte[]? buffer)
    {
        Tintegr = ((SetPschCommands?)modelCommands)?.ConvertBytesToTimeIntegr(buffer?.Skip(2).Take(1).ToArray());
        return new ResponsePointResult() { Options = new(true, $"{nameof(PCommandType.TimeIntegr)}:{Tintegr}") };
    }
    public ResponsePointResult DeviceDate(byte[]? buffer)
    {
        var date_device = ((SetPschCommands?)modelCommands)?.ConvertBytesToDeviceDate(buffer?.Skip(1).Take(8).ToArray());
        return new ResponsePointResult() { Options = new(true, $"{nameof(PCommandType.DeviceDate)}:{date_device}") };
    }
    public ResponsePointResult KoeTransform(byte[]? buffer)
    {
        var koeTransform = ((SetPschCommands?)modelCommands)?.ConvertBytesToKoeTransform(buffer);
      
        if (koeTransform != null)
        {
            Ktu = koeTransform[0];
            Kti = koeTransform[1];
        }
        return new ResponsePointResult() { Options = new(true, $"{nameof(PCommandType.KoeTransform)}:Ktu {koeTransform?[0]} Kti {koeTransform?[1]}") };
    }
    public ResponsePointResult VariantIspoln(byte[]? buffer)
    {
        var data = ((SetPschCommands?)modelCommands)?.ConvertBytesToVariantIspoln(buffer.Skip(2).Take(2).ToArray());
        VarIspoln = data[0];
        ConstAcc = VarIspoln ?? 6400;
        MemSize = data[1];
        return new ResponsePointResult() { Options = new(true, $"{nameof(PCommandType.VariantIspoln)}: variantIspoln {VarIspoln} ConstAcc {ConstAcc} MemorySize {MemSize}") };
    }
    public ResponsePointResult CountsEnergy(byte[]? buffer)
    {
        var convertBytes = new TransformBlock<(byte[] buffer,double kt), double[]>( values =>
        {       
            var result = new double[4] { float.MinValue, float.MinValue, float.MinValue, float.MinValue };
            for (int i = 0; i < 4; i++)
            {
                result[i] = (double)(values.buffer[i * 4 + 1] * 256 * 256 * 256 + values.buffer[i * 4 + 2] * 256 * 256 + values.buffer[i * 4 + 3] * 256 + values.buffer[i * 4 + 4]) / 2 *values.kt;
            }
            return result;
        });
        var formData = new JoinBlock<DateTime?, double[], int>();
        var dataToQueries = new TransformBlock<Tuple<DateTime?, double[], int>, ResponsePointResult>(values =>
        {
            var result = new ResponsePointResult() { Options = new(false, $"{nameof(PCommandType.CountsEnergy)}: Ap {values.Item2[0]} An {values.Item2[1]} Rp {values.Item2[2]} Rn {values.Item2[3]}") }; ;
            if (values.Item1 is null) return result;
            if (values.Item2.Contains(double.MinValue))
            {
                result.Data.Add(new PointDbCommandContext(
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
                result.Options.SetStatus(true);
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
                result.Data.Add(new PointDbCommandContext(PointDbCommand.PowerHistorySproc,
                   new (string, object)[] { ("@id", values.Item3) }));
            }
            return result;
        });
        convertBytes.LinkTo(formData.Target2);
        formData.LinkTo(dataToQueries);

        formData.Target3.Post(_accPoint.Id);
        formData.Target1.Post(GetDate());
        convertBytes.Post((buffer,Kt * (ConstAcc ?? 1)));
        convertBytes.Complete();
        dataToQueries.Completion.Wait();
       
        return dataToQueries.Receive();
        //var data = ((SetPschCommands?)modelCommands)?.ConvertBytesToEnergyCounts(buffer, Kt, ConstAcc ?? 1);
        //_logger?.LogInformation($"{_accPoint} {nameof(PCommandType.CountsEnergy)}: Ap {data[0]} An {data[1]} Rp {data[2]} Rn {data[3]}");

        //var date = GetDate();
        //if (date is null) return;

        //if (data.Contains(double.MinValue))
        //{
        //    liveData.Add(new PointDbCommandContext(PointDbCommand.InsertErrors,
        //       new (string, object)[]
        //       {
        //                ("@date", date),
        //                ("@message",$"'{GetType().Name} addr {_accPoint.Addr} Нет ответа счетчика"),
        //                ("@id", _accPoint.Id)
        //       }));
        //    return;
        //}

        //liveData.Add(new PointDbCommandContext(PointDbCommand.InsertEnergy,
        //       new (string, object)[]
        //       {
        //            ("@date", date),
        //            ("@data0", data[0]),
        //            ("@data1", data[1]),
        //            ("@data2", data[2]),
        //            ("@data3", data[3]),
        //            ("@id", _accPoint.Id)
        //       }));
    }
public ResponsePointResult EnergyInstant(byte[]? buffer)
    {
        var convertBytes = new TransformBlock<byte[], ValueTuple<DateTime?, float[], int>>(buffer =>
        {
            var result = new float[4] { float.MinValue, float.MinValue, float.MinValue, float.MinValue };

            if (!(buffer[4] == 0x80 && buffer[5] == 0x7F))
            {
                result[0] = Math.Abs(BitConverter.ToSingle(buffer.Skip(2).Take(4).ToArray(), 0));
            }

            if (!(buffer[8] == 0x80 && buffer[9] == 0x7F))
            {
                result[1] = BitConverter.ToSingle(buffer.Skip(6).Take(4).ToArray(), 0);
            }

            if (!(buffer[12] == 0x80 && buffer[13] == 0x7F))
            {
                result[2] = BitConverter.ToSingle(buffer.Skip(10).Take(4).ToArray(), 0);
            }

            if (!(buffer[16] == 0x80 && buffer[17] == 0x7F))
            {
                result[3] = BitConverter.ToSingle(buffer.Skip(14).Take(4).ToArray(), 0);
            }
            return (DateTime.Now,result,_accPoint.Id);
        });
       
        var dataToQueries = new TransformBlock<ValueTuple<DateTime?, float[], int>,ResponsePointResult>(values =>
        {
            var result = new ResponsePointResult() { Options = new(!(values.Item1 is null), $"{nameof(PCommandType.InstantEnergy)}: As {values.Item2[0]} U12 {values.Item2[1]} U23 {values.Item2[2]} U31 {values.Item2[3]}")};
            
            if (result.Options.Status)
            {
                result.Data?.Add(new PointDbCommandContext(
                    PointDbCommand.UpdateInstant,
                    new (string, object)[]
                    {
                        ("@date",values.Item1?? DateTime.Now),
                        ("@data0", values.Item2[0]),
                        ("@data1", values.Item2[1]),
                        ("@data2", values.Item2[2]),
                        ("@data3", values.Item2[3]),
                        ("@id", values.Item3)
                    }));
                result.Data?.Add(new PointDbCommandContext(
                   PointDbCommand.InsertU1,
                   new (string, object)[]
                   {
                        ("@date",values.Item1?? DateTime.Now),
                        ("@data0", values.Item2[0]),
                        ("@data1", values.Item2[1]),
                        ("@data2", values.Item2[2]),
                        ("@data3", values.Item2[3]),
                        ("@id", values.Item3)
                   }));
            }
            return result;
        });
        convertBytes.LinkTo(dataToQueries);      
        convertBytes.Post(buffer);
        convertBytes.Complete();       
        return dataToQueries.Receive();
       // data?.AddRange(result.Data);
    //    var data = ((SetPschCommands?)modelCommands)?.ConvertBytesToInstantEnergy(buffer);
    ////    _logger?.LogInformation($"{_accPoint} {nameof(PCommandType.InstantEnergy)}: As {data[0]} U12 {data[1]} U23 {data[2]} U31 {data[3]}");
    //    liveData.Add(new PointDbCommandContext(PointDbCommand.UpdateInstant,
    //          new (string, object)[]
    //          {
    //                ("@date", DateTime.Now),
    //                ("@data0", data[0]),
    //                ("@data1", data[1]),
    //                ("@data2", data[2]),
    //                ("@data3", data[3]),
    //                ("@id", _accPoint.Id)
    //          }));
    //    new ResponsePointResult();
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
