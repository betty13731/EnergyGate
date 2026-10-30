using System.Data;
using EnergyGate.DeviceFactory.Implementation.Command;
using System.Threading.Tasks.Dataflow;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using EnergyGate.Core.BusinessLogic.Services;

namespace EnergyGate.DeviceFactory.Implementation.Point;

/// <summary>Получает показания и архивные данные точки учёта Mercury 230.</summary>
public class Mercury230 : AccPointDevice
{
    private (byte[], DateTime)? lastPointer;
    private byte[]? lastData;
    private bool isNewSerial;
    private int? lastAddr;   
    public Mercury230(AccPointDto accPointDto) :
        base(accPointDto) => Family = PointsFamily.Mercury230; 
    
    protected override async Task<IEnumerable<IDbCommandContext>> DataWork(IVirtualPortConnect virtualPortConnect, DateTime? energyDate = null, DateTime? powerDate = null, CancellationToken Cancel = default)
    {
        var response = new List<IDbCommandContext>();
        lastDbExec = energyDate;

        var operations = new Dictionary<PointCommandType, Func<(byte[] buffer, PointCommandType type), ResponseUnitResult>?>()
        {
            { PointCommandType.CountsEnergy, CountsEnergy },
            { PointCommandType.DeviceDate, DeviceDate }
        };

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

            operations.Clear();        
            if (IsHistory.HasValue && powerDate.HasValue && (powerDate.Value < DateTime.Now.AddHours(-2)))
            {
                if (IsHistory.Value)
                {
                    var result = await DoPower(virtualPortConnect, powerDate, Cancel);
                    response.AddRange(result);
                }
                else
                {
                    ChangeStatus(Status.Success,null);
                    response.Add(new DbCommandContext(DbCommandType.PowerHistorySproc,
                            new Dictionary<string, object>() {{ "@id", Id } }));
                }
            }
            operations.Add(PointCommandType.DisableInit, GetStatus);

            foreach (var operation in operations)
            {
                var result = await modelCommands.TryExecute(operation.Key, virtualPortConnect, AccPointDto.AddrArr,null, operation.Value, Cancel);
                ChangeStatus(result.ResponseStatus);
                response.AddRange(result.Data);
                if (GetStatus() is Status.Failed) break;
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
                 { "@message", UnitStatus.Message },
                 { "@id", Id }
             })
          );
        }
        return response;
    }    
    public ResponseUnitResult DeviceDate((byte[]? buffer, PointCommandType type) context)
    {
        var date_device = ((Mercury230Commands?)modelCommands)?.ConvertBytesToDeviceDate(context.buffer?.Skip(1).Take(8).ToArray());
        AccPointDto.DeviceDate = date_device;
        AccPointDto.LogDate = DateTime.Now;
        IsUpdated = true;
        return new ResponseUnitResult(Status.Success, $"{context.type}:{date_device}");
    }
    private byte[]? PointerToBytes(byte[]? pointer) =>
       pointer?.Concat(new byte[] { 0x1e }).ToArray();
    
    public async Task<IEnumerable<IDbCommandContext>> DoPower(IVirtualPortConnect virtualPortConnect, DateTime? date = null, CancellationToken Cancel = default)
    {
        var operations = new Dictionary<PointCommandType, (Func<(byte[] buffer, PointCommandType type), ResponseUnitResult>? action, Func<byte[]?, byte[]?> addCommand)>()
        {
            { PointCommandType.CurrentPointer,(GetCurrentPointer,null) },
            { PointCommandType.ReadFromMemory,(DataFromMemory,PointerToBytes) } 
        };
        var response = new List<IDbCommandContext>();
        var result = await modelCommands.TryExecute(PointCommandType.CurrentPointer, virtualPortConnect, AccPointDto.AddrArr, null, operations[PointCommandType.CurrentPointer].action, Cancel);
    
        ChangeStatus(result.ResponseStatus);
        
        if (GetStatus() is Status.Failed) return  response;

        result = await modelCommands.TryExecute(PointCommandType.ReadFromMemory, virtualPortConnect, AccPointDto.AddrArr,
            operations[PointCommandType.ReadFromMemory].addCommand.Invoke(lastPointer?.Item1),
            operations[PointCommandType.ReadFromMemory].action, Cancel);

        ChangeStatus(result.ResponseStatus);
        
        if (GetStatus() is Status.Failed) { return response; }
        
        Tintegr = lastData[6];

        var _T_integr_old = 0;
        var _dateBeg = date?.AddMinutes((double)(Tintegr + (Tintegr == _T_integr_old || _T_integr_old == 0 ? Tintegr : _T_integr_old)));
        DateTime? m_arxDate;
        //Проверяем дату первой записи
        try
        {
            var data = lastData.Skip(1).Take(5).Select(p => Convert.ToInt16(p.ToString("X"))).ToArray();
            m_arxDate = new DateTime(data[4]+2000, data[3], data[2], data[0], data[1], 0);
        }
        catch (Exception ex)
        {
            return response;
        }
        //  если запись существует и совпадает дата расчетная с датой архива или данные уже в архиве есть, то возврат
        if (!m_arxDate.Equals(lastPointer?.Item2) || _dateBeg > lastPointer?.Item2)
        {
            return response;
        }

        //расчет смещения для _dateBeg кол-во часовых записей
        {
            var _offset = (int?)((TimeSpan)(lastPointer?.Item2 - _dateBeg)).TotalMinutes /(Tintegr*2);
            _offset = lastAddr - _offset * 0x20;
            // это уже адрес для первой записи профиля

            lastAddr = _offset;
            if (_offset < 0)
            {
                lastAddr = (MemSize + 1 + _offset) * 0x10;
            }
            // byte first = 0x03;
            //if (lastAddr > MemSize * 0x10) lastAddr = 0x10;
            lastPointer?.Item1.SetValue((byte)0x03, 0);
            if (_offset > 0xffff)
            {
                lastPointer?.Item1.SetValue((byte)(0x80 + (int)0x03), 0);
            }

            // var tmp = new byte[] { first, (byte)(lastAddr / 256), (byte)(lastAddr  % 256) };
            // Array.Copy(tmp, lastPointer?.Item1, 3);
            lastPointer?.Item1.SetValue((byte)(lastAddr/ 256), 1);
            lastPointer?.Item1.SetValue((byte)(lastAddr % 256), 2);
        }

        //начало цикла
        var lastDate = _dateBeg;
        var isBad = false;
        while (lastDate <= lastPointer?.Item2)
        {
            // если пустая дата, то счетчик был выключен
            result = await modelCommands.TryExecute(PointCommandType.ReadFromMemory, virtualPortConnect, AccPointDto.AddrArr, 
                operations[PointCommandType.ReadFromMemory].addCommand.Invoke(lastPointer?.Item1),
                operations[PointCommandType.ReadFromMemory].action, Cancel);

            ChangeStatus(result.ResponseStatus);

            if (lastData.Take(6).Select(p => (int)p).Sum().Equals(0))
            {
                // данные будут нулевые
                m_arxDate = lastDate;
            }
            else
            {
                try
                {
                    var data = lastData.Skip(1).Take(5).Select(p => Convert.ToInt16(p.ToString("X"))).ToArray();
                    m_arxDate = new DateTime(data[4] + 2000, data[3], data[2], data[0], data[1], 0);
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
                    response.Add(new DbCommandContext(DbCommandType.InsertPower,
                      new Dictionary<string, object>()
                      {
                          {"@date", lastDate?.AddMinutes((double)-Tintegr) },
                          {"@data0", powerData .Value.Item1[0] },
                          {"@data1", powerData .Value.Item1[1] },
                          {"@data2", powerData .Value.Item1[2]},
                          {"@data3", powerData .Value.Item1[3]},
                          { "@id", Id },
                          { "@pi", Tintegr },
                          { "@bad", powerData .Value.Item2}
                      }));
                    isBad = powerData.Value.Item2;
                    ChangeStatus(Status.Success, 
                        $"{nameof(PointCommandType.ReadFromMemory)}: Date {lastDate} Ap {powerData.Value.Item1[0]} An {powerData.Value.Item1[1]} Rp {powerData.Value.Item1[2]} Rp {powerData.Value.Item1[3]}");
                }
            }

            if (GetStatus() is Status.Failed || isBad) break;
            
            lastDate = lastDate?.AddMinutes((double)Tintegr);
            GetNewAddress();            
        }
        return response;
    }
    public ResponseUnitResult DataFromMemory((byte[]? buffer, PointCommandType type) context)
    {
        lastData = context.buffer?.Skip(1).ToArray();

        return new ResponseUnitResult(Status.Success,
           $"{context.type}: Addr {Convert.ToHexString(lastPointer?.Item1)} Buffer {Convert.ToHexString(context.buffer)} Array {Convert.ToHexString(lastData)}");
    }

    private void GetNewAddress()
    {
        lastAddr += 0x10;
        if (lastAddr > MemSize * 256)
        {
            lastAddr = 0;
        }
        
        // переполнение
        Array.Copy(new byte[] { 0x03, (byte)(lastAddr /256), (byte)(lastAddr  % 256)}, lastPointer?.Item1, 3);
       
        if (lastAddr/ 0x10 > 0xffff)
        {
            lastPointer?.Item1.SetValue((byte)(0x80 + (int)0x03), 0);
        }
    }
    public ResponseUnitResult GetCurrentPointer((byte[]? buffer, PointCommandType type) context)
    {
        lastPointer = ((Mercury230Commands?)modelCommands)?.ConvertBytesToCurrentPointer(context.buffer?.Skip(1).ToArray());
        // 17 бит адреса + признак памяти 3       
        lastPointer?.Item1.SetValue((byte)0x03, 0);
        lastAddr = BytesToAddress(lastPointer?.Item1.Skip(1).ToArray());// - 0x10; // последний записанный адрес
     
        if (lastAddr > 0xffff)
        {
            lastPointer?.Item1.SetValue((byte)(0x80 + (int)0x03), 0);
        }        
        lastPointer?.Item1.SetValue((byte)(lastAddr / 256), 1);
        lastPointer?.Item1.SetValue((byte)(lastAddr % 256), 2);

        return new ResponseUnitResult(Status.Success, $"{context.type}: Addr {Convert.ToHexString(lastPointer?.Item1)} Date {lastPointer?.Item2}");
    }

    public async ValueTask<Status> Init(IVirtualPortConnect virtualPortConnect, CancellationToken Cancel = default)
    {
        var operations = new Dictionary<PointCommandType, (Func<(byte[]? buffer, PointCommandType type), ResponseUnitResult>? action, byte[]? addCommand)>()
        {
            { PointCommandType.GetStatus,(GetStatus,null) },
            { PointCommandType.SetPassword,(null, AccPointDto?.GetPassword()) },
            { PointCommandType.VariantIspoln,(VariantIspoln, null)},
            { PointCommandType.KoeTransform, (KoeTransform, null)},
        };

        foreach (var operation in operations)
        {
            if (operation.Key.Equals(PointCommandType.KoeTransform) && AccPointDto.K_use_db)
            {
                Ktu = AccPointDto.Ktu;
                Kti = AccPointDto.Kti;

                ChangeStatus(Status.Success,null);
                
                continue;
            }
            
            {
                var result = await modelCommands.TryExecute(operation.Key, virtualPortConnect, AccPointDto.AddrArr, operation.Value.addCommand, operation.Value.action, Cancel);
                ChangeStatus(result.ResponseStatus);
            }

            if (GetStatus() is Status.Failed) break;
            
            if (operation.Key.Equals(PointCommandType.VariantIspoln))
            {
                if (!isNewSerial) break;
            }           
        }
        return GetStatus();
    }
   
    public ResponseUnitResult GetStatus((byte[]? buffer, PointCommandType type) context) =>
           new ResponseUnitResult(context.buffer?[1] == 0? Status.Success : Status.Failed, $"{context.type}");

    public ResponseUnitResult VariantIspoln((byte[]? buffer, PointCommandType type) context)
    {      
        var serNumber = ((Mercury230Commands?)modelCommands)?.ConvertBytesToSerialNumber(context.buffer?.Skip(1).Take(4).ToArray());

        var response = new ResponseUnitResult( Status.Success, $"{nameof(PointCommandType.GetSerialNumber)}: SerialNumber {serNumber}");  
        
        isNewSerial = !serNumber.Equals(SerialNumber);
      
        if (isNewSerial)
        {
            SerialNumber = serNumber;
            var data = ((Mercury230Commands?)modelCommands)?.ConvertBytesToVariantIspoln(context.buffer?.Skip(11).Take(6).ToArray());
            VarIspoln = data[0];
            ConstAcc = data[1] ?? 1000;
            IsHistory = data[2] == 1;
            MemSize = data[2] == 1 ?  4095 : 0;
            response.ResponseStatus.Change(null, $"{context.type}: SerialNumber {SerialNumber} VariantIspoln [{VarIspoln}] ConstAcc [{ConstAcc}] historyFlag [{IsHistory}]");
        }
        
        return response;
    }

    public ResponseUnitResult KoeTransform((byte[]? buffer, PointCommandType type) context)
    {
        var koeTransform = ((Mercury230Commands?)modelCommands)?.ConvertBytesToKoeTransform(context.buffer);

        if (koeTransform is null) return new ResponseUnitResult(Status.Failed,null);
        
        Ktu = koeTransform[0];
        Kti = koeTransform[1];

        return new ResponseUnitResult(Status.Success, $"{context.type}: Ktu {koeTransform?[0]} Kti {koeTransform?[1]}");
    }

    public ResponseUnitResult CountsEnergy((byte[]? buffer, PointCommandType type) context)
    {
        var convertBytes = new TransformBlock<(byte[]? buffer, double kt), (DateTime?, double[], int)>(values =>
        {
            var result = new double[4] { double.MinValue, double.MinValue, double.MinValue, double.MinValue };
            
            for (int i = 0; i < 4; i++)
            {
                var out1 = (uint)(values.buffer[i * 4 + 1] * 256 * 256 + values.buffer[i * 4 + 2] * 256 * 256 * 256 + values.buffer[i * 4 + 3] + values.buffer[i * 4 + 4] * 256);                
                result[i] = (out1 == 0xFFFFFFFF) ? 0 :
                result[i] = ((double)(values.buffer[i * 4 + 1] * 256 * 256 + values.buffer[i * 4 + 2] * 256 * 256 * 256 + values.buffer[i * 4 + 3] + values.buffer[i * 4 + 4] * 256)) * values.kt / 1000;
            }

            return (GetDate(), result, AccPointDto.Id);
        });
      
        var dataToQueries = new TransformBlock<(DateTime? date, double[] data, int id), ResponseUnitResult>(values =>
        {
            var result = new ResponseUnitResult(values.data.Contains(double.MinValue)? Status.Failed : Status.Success, 
                $"{context.type}: Ap {values.data[0]} An {values.data[1]} Rp {values.data[2]} Rn {values.data[3]}");
            
            if (values.date is null) return result;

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
                    {"@date", values.date },
                        {"@message", $"TimedOut" },
                    { "@id", values.id}
                })
            );            
            return result;
        });
        convertBytes.LinkTo(dataToQueries);
        convertBytes.Post((context.buffer, Kt));
        convertBytes.Complete();
        return dataToQueries.Receive();
    }
}
