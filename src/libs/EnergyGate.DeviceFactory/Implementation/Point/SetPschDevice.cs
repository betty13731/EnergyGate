using EnergyGate.Core.BusinessLogic.Contracts;
using System.Data;
using EnergyGate.DeviceFactory.Implementation.Command;
using System.Threading.Tasks.Dataflow;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using EnergyGate.Core.BusinessLogic.Services;

namespace EnergyGate.DeviceFactory.Implementation.Point;

public class SetPschDevice : AccPointDevice
{
    private DateTime? lastDbExec;
    private (byte[], DateTime)? lastPointer;
    private byte[]? lastData;
    private bool isNewSerial;

    public SetPschDevice(AccPointDto accPointDto) :
        base(accPointDto)
    {
        IsHistory = true;
        Family = PointsFamily.SetPsh;
    }
  
    protected override async Task<IEnumerable<IDbCommandContext>> DataWork(IVirtualPortConnect virtualPortConnect, DateTime? energyDate = null, DateTime? powerDate = null, CancellationToken Cancel = default)
    {
        var response = new List<IDbCommandContext>();
        var operations = new Dictionary<PointCommandType, Func<(byte[] buffer, PointCommandType type), ResponsePointResult>?>();
        lastDbExec = energyDate;
        if (AccPointDto.IsInstantValues) operations.Add(PointCommandType.InstantEnergy, EnergyInstant);
        operations.Add(PointCommandType.DeviceDate, DeviceDate);
       
        if (energyDate.HasValue)
        {   
            if (AccPointDto.IsLinePhaseVoltage) operations.Add(PointCommandType.U1Energy, EnergyU1);
            operations.Add(PointCommandType.CountsEnergy, CountsEnergy);
        }
        virtualPortConnect.Options.ReadTimeout = 1500;
        virtualPortConnect.Options.WriteTimeout = 1500;
        virtualPortConnect.Options.Parity = AccPointDto.Parity;
        virtualPortConnect.Options.SleepRead = 150;

        var init = await Init(virtualPortConnect, Cancel);
        if (init)
        {
            foreach (var operation in operations)
            {
                var result = await modelCommands.TryExecute(operation.Key, virtualPortConnect, AccPointDto.AddrArr, null, operation.Value, Cancel);
                DeviceStatus = result.Options;
                
                
                response.AddRange(result.Data);
                if (!DeviceStatus.Status) break;
            }

            if (DeviceStatus.Status && (powerDate !=null) && (powerDate < DateTime.Now.AddHours(-2)))
            {
                if (IsHistory.HasValue && IsHistory.Value)
                {
                    var result = await DoPower(virtualPortConnect, powerDate, Cancel);
                    response.AddRange(result);
                    return response;
                }
            }
        }
        else
        {
            if (energyDate.HasValue)
            {
                response.Add(new DbCommandContext(
                  DbCommandType.InsertError,
                  new Dictionary<string, object>()
                  {
                        { "@date", energyDate },
                        {"@message", DeviceStatus.Message },
                        { "@id", AccPointDto.Id }
                  })
              );
            }
        }
        return response;
    }

    private byte[]? PointerToBytes (byte[]? pointer) =>
         pointer?.Concat(new byte[] { 0x08 }).ToArray();
        
    public async Task<IEnumerable<IDbCommandContext>> DoPower(IVirtualPortConnect virtualPortConnect, DateTime? date = null, CancellationToken Cancel = default)
    {
        var response = new List<IDbCommandContext>();
        if (!date.HasValue) return response;
        var operations = new Dictionary<PointCommandType, (Func<(byte[] buffer, PointCommandType type), ResponsePointResult>? action, Func<byte[]?, byte[]?> addCommand)>()
        {
            {PointCommandType.CurrentPointer,(GetCurrentPointer,null) },
            {PointCommandType.ReadFromMemory,(DataFromMemory,PointerToBytes)}
        };
       
        var result = await modelCommands.TryExecute(PointCommandType.CurrentPointer, virtualPortConnect,AccPointDto.AddrArr, null, operations[PointCommandType.CurrentPointer].action, Cancel);
        DeviceStatus = result.Options;
     
        if (date > lastPointer?.Item2) return response;
        
        result = await modelCommands.TryExecute(PointCommandType.ReadFromMemory, virtualPortConnect, AccPointDto.AddrArr, operations[PointCommandType.ReadFromMemory].addCommand.Invoke(lastPointer?.Item1),
            operations[PointCommandType.ReadFromMemory].action, Cancel);

        DeviceStatus = result.Options;
        while ((byte)(lastData?[0] + lastData?[1] + lastData?[2] + lastData?[3] + lastData?[4] + lastData?[5]) != lastData?[6] | lastData?[6] == 0)
        {
            GetNewAddress();
            result = await modelCommands.TryExecute(PointCommandType.ReadFromMemory, virtualPortConnect, AccPointDto.AddrArr, operations[PointCommandType.ReadFromMemory].addCommand.Invoke(lastPointer?.Item1),
              operations[PointCommandType.ReadFromMemory].action, Cancel);
            DeviceStatus = result.Options;
        }
        var lastDate = lastPointer?.Item2;
        try
        {
            var data = lastData?.Take(4).Select(p => Convert.ToInt16(p.ToString("X"))).ToArray();
            lastDate = new DateTime(2000 + data[3], data[2], data[1], data[0], 0, 0, 0);
            DeviceStatus = new(true, $"{nameof(PointCommandType.ReadFromMemory)}: Addr {Convert.ToHexString(lastPointer?.Item1)} Date {lastDate}");
        }
        catch (Exception ex) { }
       
        var dt = lastDate;
        var nullrec = 0;

        while (lastDate > date?.AddMinutes((double)Tintegr) && dt > date?.AddMinutes((double)Tintegr * 2) && nullrec <= 100)
        {
            GetNewAddress();
            result = await modelCommands.TryExecute(PointCommandType.ReadFromMemory,virtualPortConnect, AccPointDto.AddrArr, operations[PointCommandType.ReadFromMemory].addCommand.Invoke(lastPointer?.Item1),
            operations[PointCommandType.ReadFromMemory].action, Cancel);
            DeviceStatus = result.Options;

            if ((byte)(lastData?[0] + lastData?[1] + lastData?[2] + lastData?[3] + lastData?[4] + lastData?[5]) ==lastData?[6] && !lastData[6].Equals(0) && !lastData[1].Equals(0) && !lastData[2].Equals(0))
            {
                try
                {
                    var bytesToHex = lastData?.Take(4).Select(p => Convert.ToInt16(p.ToString("X"))).ToArray();
                    lastDate = new DateTime(2000 + bytesToHex[3], bytesToHex[2], bytesToHex[1], bytesToHex[0], 0, 0);
                    DeviceStatus = new(true, $"{nameof(PointCommandType.ReadFromMemory)}: Addr {Convert.ToHexString(lastPointer?.Item1)} Date {lastDate}");

                    nullrec = 0;
                }
                catch (Exception ex)
                {
                    DeviceStatus = new(false,$"{nameof(PointCommandType.ReadFromMemory)}: Addr {Convert.ToHexString(lastPointer?.Item1)} Array {Convert.ToHexString(lastData)}");
                }
                continue;
            }
            nullrec++;
        }
        if (nullrec > 100) return response;
        GetNewAddress(true);

        while (lastDate < lastPointer?.Item2.AddHours(-1))
        {
            result = await modelCommands.TryExecute(PointCommandType.ReadFromMemory, virtualPortConnect, AccPointDto.AddrArr, operations[PointCommandType.ReadFromMemory].addCommand.Invoke(lastPointer?.Item1),
            operations[PointCommandType.ReadFromMemory].action, Cancel);
            DeviceStatus = result.Options;
            if (!DeviceStatus.Status) break;

            if (((int)(lastData[0] + lastData[1] + lastData[2] + lastData[3] + lastData[4] + lastData[5]) == (int)lastData[6]) &&
               !lastData.Take(7).Select(p => (int)p).Sum().Equals(0) && !lastData[1].Equals(0) && !lastData[2].Equals(0)) // Заголовок
            {
                var bytesToHex = lastData.Take(4).Select(p => Convert.ToInt16(p.ToString("X"))).ToArray();
                dt = new DateTime(2000 + bytesToHex[3], bytesToHex[2], bytesToHex[1], bytesToHex[0], 0, 0);
                DeviceStatus = new(true, $"{nameof(PointCommandType.ReadFromMemory)}: Addr {Convert.ToHexString(lastPointer?.Item1)} Date {lastDate}");

                if (dt.Equals(lastDate))
                { 
                    GetNewAddress(true);
                    continue;
                }
                
                while (lastDate < dt)
                {
                     response.Add(new DbCommandContext(DbCommandType.InsertPower,
                     new Dictionary<string, object>()
                         {
                                { "@date", lastDate },
                                { "@data0", 0.000000001 },
                                {"@data1", 0.000000001},
                                {"@data2", 0.000000001 },
                                { "@data3", 0.000000001},
                                { "@id", AccPointDto.Id},
                                { "@pi", Tintegr},
                                { "@bad", true}
                         }));
                     lastDate = lastDate?.AddMinutes((double)Tintegr);
                }
                GetNewAddress(true); continue;
            }
            if (lastDate > date)
            {
                var powerData = ((SetPschCommands?)modelCommands)?.ConvertBytesToPowerData(lastData, Kt, ConstAcc ?? 1, Tintegr ?? 60);
                response.Add(new DbCommandContext(DbCommandType.InsertPower,
                         new Dictionary<string, object>()
                         {
                             {"@date", lastDate },
                                {"@data0", powerData.Value.Item1[0] },
                                {"@data1", powerData.Value.Item1[1] },
                                {"@data2", powerData.Value.Item1[2] },
                                {"@data3", powerData.Value.Item1[3] },
                                {"@id", AccPointDto.Id },
                                {"@pi", Tintegr },
                                {"@bad", powerData.Value.Item2 }
                         }));
                DeviceStatus = new(true, $"{nameof(PointCommandType.ReadFromMemory)}: Date {lastDate} Bad {(powerData.Value.Item2? 'Y': 'N')} Ap {powerData.Value.Item1[0]} An {powerData.Value.Item1[1]} Rp {powerData.Value.Item1[2]} Rp {powerData.Value.Item1[3]}");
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
 
    public async ValueTask<bool> Init(IVirtualPortConnect virtualPortConnect, CancellationToken Cancel = default)
    {
        var operations = new Dictionary<PointCommandType, (Func<(byte[] buffer, PointCommandType type), ResponsePointResult>? action, byte[]? addCommand)>()
        {
            { PointCommandType.GetStatus,new(GetStatus,null) },
            { PointCommandType.SetPassword,new(null, AccPointDto?.GetPassword()) },          
            { PointCommandType.GetSerialNumber,new(GetSerialNumber, null)},
            { PointCommandType.KoeTransform, new(KoeTransform, null)},
            { PointCommandType.VariantIspoln,new(VariantIspoln, null)},
            { PointCommandType.TimeIntegr, new(TimeIntegr, null)}
        };
        foreach (var operation in operations)
        {
            if (operation.Key.Equals(PointCommandType.KoeTransform) && AccPointDto.K_use_db)
            {
                Ktu = AccPointDto.Ktu;
                Kti = AccPointDto.Kti;
                DeviceStatus.Status = true;
            }
            else
            { 
                var result = await modelCommands.TryExecute(operation.Key,virtualPortConnect, AccPointDto.AddrArr,operation.Value.addCommand, operation.Value.action, Cancel);
                DeviceStatus = result.Options;
            }
            if (DeviceStatus.Status)
            {
                if (operation.Key.Equals(PointCommandType.GetSerialNumber))
                {
                    if (isNewSerial) continue;
                    else break;
                }   
                continue;
            }
            break;
        }
        return DeviceStatus.Status;
    }

    public ResponsePointResult GetStatus((byte[]? buffer, PointCommandType type) context) =>
        new ResponsePointResult() { Options = new(context.buffer?[1] == 0,$"{context.type}") };
    
    public ResponsePointResult GetSerialNumber((byte[]? buffer, PointCommandType type) context)
    {
        var serNumber = ((SetPschCommands?)modelCommands)?.ConvertBytesToSerialNumber(context.buffer?.Skip(1).Take(4).ToArray());
        var response = new ResponsePointResult() { Options = new(true, $"{context.type}:{serNumber}")};
        isNewSerial = !serNumber.Equals(SerialNumber);
        if (isNewSerial) SerialNumber = serNumber;
        return response;
    }

    public ResponsePointResult GetCurrentPointer((byte[]? buffer, PointCommandType type) context)
    {
        lastPointer = ((SetPschCommands?)modelCommands)?.ConvertBytesToCurrentPointer(context.buffer?.Skip(1).ToArray());
        {
            var lastAddr = BytesToAddress(lastPointer?.Item1) - 8; // последний записанный адрес
            lastPointer?.Item1.SetValue((byte)(lastAddr / 256), 0);
            lastPointer?.Item1.SetValue((byte)(lastAddr % 256), 1);
        }
        return new ResponsePointResult() { Options = new(true, $"{context.type}: Addr {Convert.ToHexString(lastPointer?.Item1)}") };
    }

    public ResponsePointResult DataFromMemory((byte[]? buffer, PointCommandType type) context)
    {
        lastData = context.buffer?.Skip(1).ToArray();
        return new ResponsePointResult() { Options = new(true, $"{context.type}: Addr {Convert.ToHexString(lastPointer?.Item1)} Buffer {Convert.ToHexString(context.buffer)} Array {Convert.ToHexString(lastData)}")};
    }
   
    public ResponsePointResult TimeIntegr((byte[]? buffer, PointCommandType type) context)
    {
        Tintegr = ((SetPschCommands?)modelCommands)?.ConvertBytesToTimeIntegr(context.buffer?.Skip(2).Take(1).ToArray());
        return new ResponsePointResult() { Options = new(true, $"{context.type}:{Tintegr}") };
    }

    public ResponsePointResult DeviceDate((byte[]? buffer, PointCommandType type) context)
    {
        var date_device = ((SetPschCommands?)modelCommands)?.ConvertBytesToDeviceDate(context.buffer?.Skip(1).Take(8).ToArray());
        AccPointDto.DeviceDate = date_device;
        AccPointDto.LogDate = DateTime.Now;
        AccPointDto.IsUpdated = true;
        return new ResponsePointResult() { Options = new(true, $"{context.type}:{date_device}") };
    }

    public ResponsePointResult KoeTransform((byte[]? buffer, PointCommandType type) context)
    {
        var koeTransform = ((SetPschCommands?)modelCommands)?.ConvertBytesToKoeTransform(context.buffer);
      
        if (koeTransform != null)
        {
            Ktu = koeTransform[0];
            Kti = koeTransform[1];
        }
        return new ResponsePointResult() { Options = new(true, $"{context.type}:Ktu {koeTransform?[0]} Kti {koeTransform?[1]}") };
    }
    public ResponsePointResult VariantIspoln((byte[]? buffer, PointCommandType type) context)
    {
        var data = ((SetPschCommands?)modelCommands)?.ConvertBytesToVariantIspoln(context.buffer?.Skip(2).Take(2).ToArray());
        VarIspoln = data[0];
        ConstAcc = VarIspoln ?? 6400;
        MemSize = data[1];
        return new ResponsePointResult() { Options = new(true, $"{context.type}: variantIspoln {VarIspoln} ConstAcc {ConstAcc} MemorySize {MemSize}") };
    }
    public ResponsePointResult CountsEnergy((byte[]? buffer, PointCommandType type) context)
    {
        var convertBytes = new TransformBlock<(byte[]? buffer,int constAcc, double kt), (DateTime?, double[], int)>(values =>
        {
            var result = new double[4] { Double.MinValue, Double.MinValue, Double.MinValue , Double.MinValue };
            for (int i = 0; i < 4; i++)
            {
                result[i] = (double)(values.buffer[i * 4 + 1] * 256 * 256 * 256 + values.buffer[i * 4 + 2] * 256 * 256 + values.buffer[i * 4 + 3] * 256 + values.buffer[i * 4 + 4]) /(2 * values.constAcc) * values.kt;
            }
            return (GetDate(), result, AccPointDto.Id);
        });

        var dataToQueries = new TransformBlock<(DateTime? date, double[] data, int id), ResponsePointResult>(values =>
        {
            var result = new ResponsePointResult() { Options = new(!values.data.Contains(double.MinValue),
                $"{context.type}: Ap {values.data[0]} An {values.data[1]} Rp {values.data[2]} Rn {values.data[3]}") };

            if (!values.date.HasValue) return result;
            if (result.Options.Status)
            {
                result.Data?.Add(new DbCommandContext(
                 DbCommandType.InsertEnergy,
                   new Dictionary<string, object>()
                   {
                       { "@date", values.date },
                       {"@data0", values.data[0]},
                       {"@data1", values.data[1]},
                       {"@data2", values.data[2]},
                       {"@data3", values.data[3]},
                       { "@id", values.id }
                   }));          
            }
            else
            {
                result.Data?.Add(new DbCommandContext(
                       DbCommandType.InsertError,
                       new Dictionary<string, object>()
                       {
                        { "@date", values.date },
                        {"@message", $"TimedOut" },
                        { "@id", values.id }
                       })
                   );
            }
            return result;
        });
        convertBytes.LinkTo(dataToQueries);
        convertBytes.Post((context.buffer, (ConstAcc ?? 1), Kt));
        convertBytes.Complete();
             
        return dataToQueries.Receive();
    }
    public ResponsePointResult EnergyInstant((byte[]? buffer, PointCommandType type) context)
    {
        var convertBytes = new TransformBlock<byte[]?, (DateTime?, double[], int)>(buffer =>
        {
            var result = new double[4] { Double.MinValue, Double.MinValue, Double.MinValue, Double.MinValue };

            if (!(buffer[4] == 0x80 && buffer[5] == 0x7F))
            {
                result[0] =Math.Round(Math.Abs(BitConverter.ToSingle(buffer.Skip(2).Take(4).ToArray(), 0)),2);
            }

            if (!(buffer[8] == 0x80 && buffer[9] == 0x7F))
            {
                result[1] = Math.Round(BitConverter.ToSingle(buffer.Skip(6).Take(4).ToArray(), 0),2);
            }

            if (!(buffer[12] == 0x80 && buffer[13] == 0x7F))
            {
                result[2] = Math.Round(BitConverter.ToSingle(buffer.Skip(10).Take(4).ToArray(), 0),2);
            }

            if (!(buffer[16] == 0x80 && buffer[17] == 0x7F))
            {
                result[3] = Math.Round(BitConverter.ToSingle(buffer.Skip(14).Take(4).ToArray(), 0), 2);
            }
            return (DateTime.Now,result,AccPointDto.Id);
        });
       
        var dataToQueries = new TransformBlock<(DateTime? date, double[] data, int id),ResponsePointResult>(values =>
        {
            var result = new ResponsePointResult() { Options = new(!values.data.Contains(double.MinValue), 
                $"{context.type}: As {values.data[0]} U12 {values.data[1]} U23 {values.data[2]} U31 {values.data[3]}")};
            
            if (result.Options.Status)
            {
                result.Data?.Add(new DbCommandContext(
                    DbCommandType.UpdateInstant,
                    new Dictionary<string, object>()
                    {
                        {"@date",values.date?? DateTime.Now },
                       {"@data0", values.data[0]},
                       {"@data1", values.data[1]},
                       {"@data2", values.data[2]},
                       {"@data3", values.data[3]},
                        { "@id", values.id }
                    }));
            }
            return result;
        });
        convertBytes.LinkTo(dataToQueries);      
        convertBytes.Post(context.buffer);
        convertBytes.Complete();       
        return dataToQueries.Receive();
    }
    public ResponsePointResult EnergyU1((byte[]? buffer, PointCommandType type) context)
    {
        var convertBytes = new TransformBlock<byte[]?, (DateTime?, double[], int)>(buffer =>
        {
            var result = new double[4] { double.MinValue, double.MinValue, double.MinValue, double.MinValue };

            if (!(buffer[8] == 0x80 && buffer[9] == 0x7F))
            {
                result[1] = Math.Round(BitConverter.ToSingle(buffer.Skip(6).Take(4).ToArray(), 0), 2);
            }
            return (GetDate(), result, AccPointDto.Id);
        });

        var dataToQueries = new TransformBlock<(DateTime? date, double[] data, int id), ResponsePointResult>(values =>
        {
            var result = new ResponsePointResult() { Options = new(!values.data[1].Equals(double.MinValue), $"{context.type}: U12 {values.data[1]}") };
            if (values.date is null) return result; 
            if (result.Options.Status)
            {
                result.Data?.Add(new DbCommandContext(
                     DbCommandType.InsertVoltage,
                       new Dictionary<string, object>()
                       {
                           {"@date",values.date?? DateTime.Now },
                           {"@data1", values.data[1] },
                           {"@id", values.id }
                       }));
            }
            return result;
        });
        convertBytes.LinkTo(dataToQueries);
        convertBytes.Post(context.buffer);
        convertBytes.Complete();
        return dataToQueries.Receive();
    }

    public DateTime? GetDate()
    {
        //var result = DateTime.Now;
        //if (result.Minute >= 53 && result.Minute <= 59)
        //{
        //    if (lastDbExec is null || !lastDbExec.Value.Hour.Equals(result.Hour))
        //    {
        //        lastDbExec = result;
        //        return new DateTime(result.Year, result.Month, result.Day, result.Hour, 56, 0);
        //    }
        //}
        return lastDbExec;
    }
}
