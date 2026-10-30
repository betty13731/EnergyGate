using EnergyGate.Core.BusinessLogic.Contracts;
using System.Data;
using EnergyGate.DeviceFactory.Implementation.Command;
using System.Threading.Tasks.Dataflow;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using EnergyGate.Core.BusinessLogic.Services;

namespace EnergyGate.DeviceFactory.Implementation.Point;

/// <summary>Получает показания и архивные данные точки учёта СЭТ-ПСЧ.</summary>
public class SetPsch : AccPointDevice
{
    private (byte[], DateTime)? lastPointer;
    private byte[]? lastData;
    private bool isNewSerial;

    public SetPsch(AccPointDto accPointDto) :
        base(accPointDto)
    {
        IsHistory = true;
        Family = PointsFamily.SetPsh;
    }
  
    protected override async Task<IEnumerable<IDbCommandContext>> DataWork(IVirtualPortConnect virtualPortConnect, DateTime? energyDate = null, DateTime? powerDate = null, CancellationToken Cancel = default)
    {
        var response = new List<IDbCommandContext>();
        var operations = new Dictionary<PointCommandType, Func<(byte[] buffer, PointCommandType type), ResponseUnitResult>?>();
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
        virtualPortConnect.Options.Serial.Parity = AccPointDto.Parity;
        virtualPortConnect.Options.SleepRead = 150;

        var init = await Init(virtualPortConnect, Cancel);

        if (init is Status.Success)
        {
            foreach (var operation in operations)
            {
                var result = await modelCommands.TryExecute(operation.Key, virtualPortConnect, AccPointDto.AddrArr, null, operation.Value, Cancel);
                ChangeStatus(result.ResponseStatus);

                response.AddRange(result.Data);
                if (GetStatus() is Status.Failed) break;
            }

            if (GetStatus() is Status.Success && (powerDate !=null) && (powerDate < DateTime.Now.AddHours(-2)))
            {
                if (IsHistory.HasValue && IsHistory.Value)
                {
                    var result = await DoPower(virtualPortConnect, powerDate, Cancel);
                    response.AddRange(result);
                    return response;
                }
            }
            return response;
        }
        
        if (energyDate.HasValue)
        {
            response.Add(new DbCommandContext(
                DbCommandType.InsertError,
                new Dictionary<string, object>()
                {
                    { "@date", energyDate },
                    {"@message", UnitStatus.Message },
                    { "@id", Id }
                })
            );
        }
        return response;
    }

    private byte[]? PointerToBytes (byte[]? pointer) =>
         pointer?.Concat(new byte[] { 0x08 }).ToArray();
        
    public async Task<IEnumerable<IDbCommandContext>> DoPower(IVirtualPortConnect virtualPortConnect, DateTime? date = null, CancellationToken Cancel = default)
    {
        var response = new List<IDbCommandContext>();
        if (!date.HasValue) return response;
        var operations = new Dictionary<PointCommandType, (Func<(byte[] buffer, PointCommandType type), ResponseUnitResult>? action, Func<byte[]?, byte[]?> addCommand)>()
        {
            {PointCommandType.CurrentPointer,(GetCurrentPointer,null) },
            {PointCommandType.ReadFromMemory,(DataFromMemory,PointerToBytes)}
        };
       
        var result = await modelCommands.TryExecute(PointCommandType.CurrentPointer, virtualPortConnect,AccPointDto.AddrArr, null, operations[PointCommandType.CurrentPointer].action, Cancel);
        ChangeStatus(result.ResponseStatus);
     
        if (date > lastPointer?.Item2) return response;
        
        result = await modelCommands.TryExecute(PointCommandType.ReadFromMemory, virtualPortConnect, AccPointDto.AddrArr, operations[PointCommandType.ReadFromMemory].addCommand.Invoke(lastPointer?.Item1),
            operations[PointCommandType.ReadFromMemory].action, Cancel);

        ChangeStatus(result.ResponseStatus);
        
        while ((lastData is not null) && ((byte)(lastData?[0] + lastData?[1] + lastData?[2] + lastData?[3] + lastData?[4] + lastData?[5]) != lastData?[6] | lastData?[6] == 0))
        {
            GetNewAddress();
            result = await modelCommands.TryExecute(PointCommandType.ReadFromMemory, virtualPortConnect, AccPointDto.AddrArr, operations[PointCommandType.ReadFromMemory].addCommand.Invoke(lastPointer?.Item1),
              operations[PointCommandType.ReadFromMemory].action, Cancel);
            ChangeStatus(result.ResponseStatus);
        }
        
        if (lastData is null) return response;
        var lastDate = lastPointer?.Item2;
        
        try
        {
            var data = lastData?.Take(4).Select(p => Convert.ToInt16(p.ToString("X"))).ToArray();
            lastDate = new DateTime(2000 + data[3], data[2], data[1], data[0], 0, 0, 0);
            
            ChangeStatus(Status.Success, $"{nameof(PointCommandType.ReadFromMemory)}: Addr {Convert.ToHexString(lastPointer?.Item1)} Date {lastDate}");
        }
        catch (Exception ex) { }
       
        var dt = lastDate;
        var nullrec = 0;

        while (lastDate > date?.AddMinutes((double)Tintegr) && dt > date?.AddMinutes((double)Tintegr * 2) && nullrec <= 100)
        {
            GetNewAddress();
            result = await modelCommands.TryExecute(PointCommandType.ReadFromMemory,virtualPortConnect, AccPointDto.AddrArr, operations[PointCommandType.ReadFromMemory].addCommand.Invoke(lastPointer?.Item1),
            operations[PointCommandType.ReadFromMemory].action, Cancel);
            
            ChangeStatus(result.ResponseStatus);

            if ((byte)(lastData?[0] + lastData?[1] + lastData?[2] + lastData?[3] + lastData?[4] + lastData?[5]) ==lastData?[6] && !lastData[6].Equals(0) && !lastData[1].Equals(0) && !lastData[2].Equals(0))
            {
                try
                {
                    var bytesToHex = lastData?.Take(4).Select(p => Convert.ToInt16(p.ToString("X"))).ToArray();
                    lastDate = new DateTime(2000 + bytesToHex[3], bytesToHex[2], bytesToHex[1], bytesToHex[0], 0, 0);
                    ChangeStatus(Status.Success, $"{nameof(PointCommandType.ReadFromMemory)}: Addr {Convert.ToHexString(lastPointer?.Item1)} Date {lastDate}");

                    nullrec = 0;
                }
                catch (Exception ex)
                {
                    ChangeStatus(Status.Failed, $"{nameof(PointCommandType.ReadFromMemory)}: Addr {Convert.ToHexString(lastPointer?.Item1)} Array {Convert.ToHexString(lastData)}");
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
            ChangeStatus(result.ResponseStatus);
           
            if (GetStatus() is Status.Failed) break;

            if (((int)(lastData[0] + lastData[1] + lastData[2] + lastData[3] + lastData[4] + lastData[5]) == (int)lastData[6]) &&
               !lastData.Take(7).Select(p => (int)p).Sum().Equals(0) && !lastData[1].Equals(0) && !lastData[2].Equals(0)) // Заголовок
            {
                var bytesToHex = lastData.Take(4).Select(p => Convert.ToInt16(p.ToString("X"))).ToArray();
                dt = new DateTime(2000 + bytesToHex[3], bytesToHex[2], bytesToHex[1], bytesToHex[0], 0, 0);
                
                ChangeStatus(Status.Success, $"{nameof(PointCommandType.ReadFromMemory)}: Addr {Convert.ToHexString(lastPointer?.Item1)} Date {lastDate}");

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
                                { "@id", Id},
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
                                {"@id", Id },
                                {"@pi", Tintegr },
                                {"@bad", powerData.Value.Item2 }
                         }));
                ChangeStatus(Status.Success, $"{nameof(PointCommandType.ReadFromMemory)}: Date {lastDate} Bad {(powerData.Value.Item2? 'Y': 'N')} Ap {powerData.Value.Item1[0]} An {powerData.Value.Item1[1]} Rp {powerData.Value.Item1[2]} Rp {powerData.Value.Item1[3]}");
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
 
    public async ValueTask<Status> Init(IVirtualPortConnect virtualPortConnect, CancellationToken Cancel = default)
    {
        var operations = new Dictionary<PointCommandType, (Func<(byte[] buffer, PointCommandType type), ResponseUnitResult>? action, byte[]? addCommand)>()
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
                
                UnitStatus.Change(Status.Success,null);
                continue;
            }
            { 
                var result = await modelCommands.TryExecute(operation.Key,virtualPortConnect, AccPointDto.AddrArr,operation.Value.addCommand, operation.Value.action, Cancel);
                ChangeStatus(result.ResponseStatus);
            }
            if (GetStatus() is Status.Failed) break;
            
            if (operation.Key.Equals(PointCommandType.GetSerialNumber))
            {
               if (!isNewSerial) break;    
            }
        }

        return GetStatus();
    }

    public ResponseUnitResult GetStatus((byte[]? buffer, PointCommandType type) context) =>
        new ResponseUnitResult(context.buffer?[1] == 0, $"{context.type}");
    
    public ResponseUnitResult GetSerialNumber((byte[]? buffer, PointCommandType type) context)
    {
        var serNumber = ((SetPschCommands?)modelCommands)?.ConvertBytesToSerialNumber(context.buffer?.Skip(1).Take(4).ToArray());
        var response = new ResponseUnitResult(true, $"{context.type}: {serNumber}");
        isNewSerial = !(serNumber == SerialNumber);
        if (isNewSerial) SerialNumber = serNumber;
        return response;
    }

    public ResponseUnitResult GetCurrentPointer((byte[]? buffer, PointCommandType type) context)
    {
        lastPointer = ((SetPschCommands?)modelCommands)?.ConvertBytesToCurrentPointer(context.buffer?.Skip(1).ToArray());
        {
            var lastAddr = BytesToAddress(lastPointer?.Item1) - 8; // последний записанный адрес
            lastPointer?.Item1.SetValue((byte)(lastAddr / 256), 0);
            lastPointer?.Item1.SetValue((byte)(lastAddr % 256), 1);
        }
        return new ResponseUnitResult(true, $"{context.type}: Addr {Convert.ToHexString(lastPointer?.Item1)}");
    }

    public ResponseUnitResult DataFromMemory((byte[]? buffer, PointCommandType type) context)
    {
        lastData = context.buffer?.Skip(1).ToArray();
        return new ResponseUnitResult(true,
            $"{context.type}: Addr {Convert.ToHexString(lastPointer?.Item1)} Buffer {Convert.ToHexString(context.buffer)} Array {Convert.ToHexString(lastData)}");
    }
   
    public ResponseUnitResult TimeIntegr((byte[]? buffer, PointCommandType type) context)
    {
        Tintegr = ((SetPschCommands?)modelCommands)?.ConvertBytesToTimeIntegr(context.buffer?.Skip(2).Take(1).ToArray());
        return new ResponseUnitResult(true, $"{context.type}: {Tintegr}");
    }

    public ResponseUnitResult DeviceDate((byte[]? buffer, PointCommandType type) context)
    {
        var date_device = ((SetPschCommands?)modelCommands)?.ConvertBytesToDeviceDate(context.buffer?.Skip(1).Take(8).ToArray());
        AccPointDto.DeviceDate = date_device;
        AccPointDto.LogDate = DateTime.Now;
        IsUpdated = true;
        return new ResponseUnitResult(true, $"{context.type}: {date_device}");
    }

    public ResponseUnitResult KoeTransform((byte[]? buffer, PointCommandType type) context)
    {
        var koeTransform = ((SetPschCommands?)modelCommands)?.ConvertBytesToKoeTransform(context.buffer);
      
        if (koeTransform != null)
        {
            Ktu = koeTransform[0];
            Kti = koeTransform[1];
        }
        return new ResponseUnitResult(true, $"{context.type}: Ktu {koeTransform?[0]} Kti {koeTransform?[1]}");
    }
    public ResponseUnitResult VariantIspoln((byte[]? buffer, PointCommandType type) context)
    {
        var data = ((SetPschCommands?)modelCommands)?.ConvertBytesToVariantIspoln(context.buffer?.Skip(2).Take(2).ToArray());
        VarIspoln = data[0];
        ConstAcc = VarIspoln ?? 6400;
        MemSize = data[1];
        return new ResponseUnitResult(true, $"{context.type}: variantIspoln {VarIspoln} ConstAcc {ConstAcc} MemorySize {MemSize}");
    }
    public ResponseUnitResult CountsEnergy((byte[]? buffer, PointCommandType type) context)
    {
        var convertBytes = new TransformBlock<(byte[]? buffer,int constAcc, double kt), (DateTime?, double[], int)>(values =>
        {
            var result = new double[4] { Double.MinValue, Double.MinValue, Double.MinValue , Double.MinValue };
            for (int i = 0; i < 4; i++)
            {
                result[i] = (double)(values.buffer[i * 4 + 1] * 256 * 256 * 256 + values.buffer[i * 4 + 2] * 256 * 256 + values.buffer[i * 4 + 3] * 256 + values.buffer[i * 4 + 4]) /(2 * values.constAcc) * values.kt;
            }
            return (GetDate(), result, Id);
        });

        var dataToQueries = new TransformBlock<(DateTime? date, double[] data, int id), ResponseUnitResult>(values =>
        {
            var result = new ResponseUnitResult(!values.data.Contains(double.MinValue),
                $"{context.type}: Ap {values.data[0]} An {values.data[1]} Rp {values.data[2]} Rn {values.data[3]}");

            if (!values.date.HasValue) return result;
            if (result.GetStatus() is Status.Success)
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
                return result;
            }
            
            result.Data?.Add(new DbCommandContext(
                    DbCommandType.InsertError,
                    new Dictionary<string, object>()
                    {
                    { "@date", values.date },
                    {"@message", $"TimedOut" },
                    { "@id", values.id }
                    })
                );
            return result;
        });
        convertBytes.LinkTo(dataToQueries);
        convertBytes.Post((context.buffer, ConstAcc ?? 1, Kt));
        convertBytes.Complete();
             
        return dataToQueries.Receive();
    }
    public ResponseUnitResult EnergyInstant((byte[]? buffer, PointCommandType type) context)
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
            return (DateTime.Now,result,Id);
        });
       
        var dataToQueries = new TransformBlock<(DateTime? date, double[] data, int id),ResponseUnitResult>(values =>
        {
            var result = new ResponseUnitResult(!values.data.Contains(double.MinValue), 
                $"{context.type}: As {values.data[0]} U12 {values.data[1]} U23 {values.data[2]} U31 {values.data[3]}");
            
            if (result.GetStatus() is Status.Success)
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
    public ResponseUnitResult EnergyU1((byte[]? buffer, PointCommandType type) context)
    {
        var convertBytes = new TransformBlock<byte[]?, (DateTime?, double[], int)>(buffer =>
        {
            var result = new double[4] { double.MinValue, double.MinValue, double.MinValue, double.MinValue };

            if (!(buffer[8] == 0x80 && buffer[9] == 0x7F))
            {
                result[1] = Math.Round(BitConverter.ToSingle(buffer.Skip(6).Take(4).ToArray(), 0), 2);
            }
            return (GetDate(), result, Id);
        });

        var dataToQueries = new TransformBlock<(DateTime? date, double[] data, int id), ResponseUnitResult>(values =>
        {
            var result = new ResponseUnitResult(!values.data[1].Equals(double.MinValue), $"{context.type}: U12 {values.data[1]}");
            if (values.date is null) return result; 
            if (result.GetStatus() is Status.Success)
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
}
