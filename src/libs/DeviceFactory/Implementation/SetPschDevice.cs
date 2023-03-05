using EnergyGate.DeviceFactory.Abstractions;
using EnergyGate.EntityFramework;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using EnergyGate.Domen;
using System.Collections;
using System.Data;
using EnergyGate.Exceptions;

namespace EnergyGate.DeviceFactory.Implementation;

public class SetPschDevice:AccPointDevice
{
    private DateTime? lastDbExec;
    private ValueTuple<byte[], DateTime>? lastPointer;
    private byte[]? lastData;
    
    public SetPschDevice(AccPoint accPoint, ModelCommands commands, IVirtualPortConnect serialConnect, IDbContextFactory<PointDataContext> contextFactory, ILogger<IBaseDevice> logger) :
        base(accPoint, commands, contextFactory, serialConnect, logger)
    {
        IsHistory = true;
    }
    public override Task<bool> GetLiveDataAsync(CancellationToken Cancel = default) {
        if (_accPoint.Stop_dev) {
            Status = !_accPoint.Stop_dev;
            Task<bool>.FromResult(Status);
        }
        _virtualPortConnect.Options.Parity = _accPoint.Parity;
        _virtualPortConnect.Options.ReadTimeout = 1500;
        _virtualPortConnect.Options.WriteTimeout = 1500;
        _virtualPortConnect.Options.SleepRead = 100;
        if (Init()) {
            Status = TryExecute(PCommandType.CountsEnergy, CountsEnergy);
            if (_accPoint.U1)
            {
                Status = TryExecute(PCommandType.InstantEnergy,EnergyInstant);
            }
        }
        return Task<bool>.FromResult(Status);
    }
    public override Task<bool> GetHistoryDataAsync(CancellationToken Cancel = default) {
        if (Init()) {
            if (IsHistory.HasValue && Status) {
                if (IsHistory.Value)
                {
                    DoPower();
                }
            }
        }
        return Task<bool>.FromResult(Status);
    }
    public async void DoPower() 
    {           
        var result = TryExecute(PCommandType.CurrentPointer, GetCurrentPointer);

        if (_accPoint.LastPowerDate is null || _accPoint.LastPowerDate > lastPointer?.Item2) return;
        result = TryExecute(PCommandType.ReadFromMemory, DataFromMemory, lastPointer?.Item1.Concat(new byte[] { 0x08 }).ToArray());

        while (lastData?.Take(6).Select(p => (int)p).ToArray().Sum() != lastData?[6] | lastData?[6] == 0) {
            GetNewAddress();
            result = TryExecute(PCommandType.ReadFromMemory, DataFromMemory, lastPointer?.Item1.Concat(new byte[] { 0x08 }).ToArray());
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
            lastDate = new DateTime(2000+data[3], data[2], data[1], data[0], 0, 0,0);
        }
        catch (Exception ex) 
        {
        }
        var dt = lastDate;
        int nullrec = 0;
      
        while (lastDate > _accPoint.LastPowerDate?.AddMinutes((double)Tintegr) && dt > _accPoint.LastPowerDate?.AddMinutes((double)Tintegr *2) && (nullrec <= 100))
        {
            GetNewAddress();
            result = TryExecute(PCommandType.ReadFromMemory, DataFromMemory, lastPointer?.Item1.Concat(new byte[] { 0x08 }).ToArray());
             
            if (lastData.Take(6).Select(p => (int)p).Sum().Equals(lastData[6]) && !lastData[6].Equals(0) && !lastData[1].Equals(0) && !lastData[2].Equals(0)) 
            {
                try {
                    var data = lastData?.Take(4).Select(p => Convert.ToInt16(p.ToString("X"))).ToArray();
                    lastDate = new DateTime(2000+data[3], data[2], data[1], data[0], 0, 0,0);
                    nullrec = 0;
                }
                catch (Exception ex) {
                    _logger?.LogInformation($"{_accPoint} {nameof(PCommandType.ReadFromMemory)}: Addr {Convert.ToHexString(lastPointer?.Item1)} Array {Convert.ToHexString(lastData)}");
                }
                continue;
            }
            nullrec++;
        }
        if (nullrec > 100) return;
        GetNewAddress(true);
       
        var records = new List<Tuple<DateTime?, bool, double[]>>();
        while (lastDate < lastPointer?.Item2.AddHours(-1)) {
            result = TryExecute(PCommandType.ReadFromMemory, DataFromMemory, lastPointer?.Item1.Concat(new byte[] { 0x08 }).ToArray());
            if (!result) break;
         
            if (lastData.Take(6).Select(p => (int)p).Sum().Equals(lastData[6]) &&
               !lastData.Take(7).Select(p => (int)p).Sum().Equals(0) && !lastData[1].Equals(0) && !lastData[2].Equals(0)) // Заголовок
            {
                var data = lastData.Take(4).Select(p => Convert.ToInt16(p.ToString("X"))).ToArray();
                dt = new DateTime(2000+data[3], data[2], data[1], data[0], 0, 0);

                if (dt != lastDate) {
                    while (lastDate < dt) {
                        using (var context = await _dbContextFactory.CreateDbContextAsync()) {                          
                            var parameters = new object[] {
                                CreateDbParameter("@date", lastDate),
                                CreateDbParameter("@data0", 0.000000001),
                                CreateDbParameter("@data1",0.000000001),
                                CreateDbParameter("@data2", 0.000000001),
                                CreateDbParameter("@data3",0.000000001),
                                CreateDbParameter("@id", _accPoint.Id),
                                CreateDbParameter("@pi", Tintegr),
                                CreateDbParameter("@bad", "Y")
                            };
                            var response = await context.Database.ExecuteSqlRawAsync(InsertPower, parameters);
                        };
                        lastDate = lastDate?.AddMinutes((double)Tintegr);
                    }
                }
            }
            else {
                if (lastDate > _accPoint.LastPowerDate) {
                    var data = (_commands as SetPschCommands)?.ConvertBytesToPowerData(lastData,Kt,ConstAcc??1,Tintegr??60);
                    records.Add(Tuple.Create(lastDate, data.Value.Item2, data.Value.Item1));
                    _logger?.LogInformation($"{_accPoint} {nameof(PCommandType.ReadFromMemory)}: Date {lastDate} Ap {data.Value.Item1[0]} An {data.Value.Item1[1]} Rp {data.Value.Item1[2]} Rp {data.Value.Item1[3]}  ");
                    if (records.Count > 50) {
                        using (var context = await _dbContextFactory.CreateDbContextAsync()) {
                            foreach (var item in records) {
                                var parameters = new object[] {
                                    CreateDbParameter("@date", item.Item1),
                                    CreateDbParameter("@data0", item.Item3[0]),
                                    CreateDbParameter("@data1", item.Item3[1]),
                                    CreateDbParameter("@data2", item.Item3[2]),
                                    CreateDbParameter("@data3", item.Item3[3]),
                                    CreateDbParameter("@id", _accPoint.Id),
                                    CreateDbParameter("@pi", Tintegr),
                                    CreateDbParameter("@bad", item.Item2 ? "Y" : "N")
                                };
                                var response = await context.Database.ExecuteSqlRawAsync(InsertPower, parameters);
                            }
                        };
                    }
                }
                lastDate = lastDate?.AddMinutes((double)Tintegr);
            }
            GetNewAddress(true);
        }
        if (records.Count > 0) {
            using (var context = await _dbContextFactory.CreateDbContextAsync()) {
                foreach (var item in records) {
                    var parameters = new object[] {
                        CreateDbParameter("@date", item.Item1),
                        CreateDbParameter("@data0", item.Item3[0]),
                        CreateDbParameter("@data1", item.Item3[1]),
                        CreateDbParameter("@data2", item.Item3[2]),
                        CreateDbParameter("@data3", item.Item3[3]),
                        CreateDbParameter("@id", _accPoint.Id),
                        CreateDbParameter("@pi", Tintegr),
                        CreateDbParameter("@bad", item.Item2 ?"Y":"N")
                    };
                    var response = await context.Database.ExecuteSqlRawAsync(InsertPower, parameters);
                    _accPoint.LastPowerDate = item.Item1;
                }
            };
        }       
    }
  
    private void GetNewAddress(bool direct = false) 
    {
        var delta = direct ? 8 : -8;
        
        var lastAddr = BytesToAddress(lastPointer?.Item1) + delta;
        var maxAddr = MemSize * 8 - ((MemSize + 1) % (1 + 60 / Tintegr)) * 8;
        if (direct) 
        {
            if (lastAddr > maxAddr) {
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
    public bool Init() {
        var result = TryExecute(PCommandType.GetStatus, GetStatus);

        if (Status) {
            result = TryExecute(PCommandType.SetPassword, null, _accPoint.GetPassword());
            if (result) {
                result = TryExecute(PCommandType.GetSerialNumber, GetSerialNumber);
                return result;
            }
        }
        return false;
    }
    public async void GetStatus(byte[]? buffer) {
        Status = buffer?[1] == 0;
    }
    public async void GetCurrentPointer(byte[]? buffer) {
        lastPointer = (_commands as SetPschCommands)?.ConvertBytesToCurrentPointer(buffer?.Skip(1).ToArray());
        {
            var lastAddr = BytesToAddress(lastPointer?.Item1) - 8; // последний записанный адрес
            lastPointer?.Item1.SetValue((byte)(lastAddr / 256), 0);
            lastPointer?.Item1.SetValue((byte)(lastAddr % 256), 1);
        }
    }
    public async void DataFromMemory(byte[]? buffer) {
        lastData = (_commands as SetPschCommands)?.ConvertBytesToMemoryData(buffer);
        _logger?.LogInformation($"{_accPoint} {nameof(PCommandType.ReadFromMemory)}: Addr {Convert.ToHexString(lastPointer?.Item1)} Buffer {Convert.ToHexString(buffer)} Array {Convert.ToHexString(lastData)}");
    }
    public async void GetSerialNumber(byte[]? buffer) {
        var serNumber = (_commands as SetPschCommands)?.ConvertBytesToSerialNumber(buffer?.Skip(1).Take(4).ToArray());
        _logger?.LogInformation($"{_accPoint} {nameof(PCommandType.GetSerialNumber)}: SerialNumber {serNumber}");
        if (serNumber is null || serNumber.Equals(SerialNumber)) return;
      
        SerialNumber = serNumber;
        var result = _accPoint.K_use_db;
        if (result) 
        {
            Ktu = _accPoint.Ktu;
            Kti = _accPoint.Kti;
        }
        else
        {
            result = TryExecute(PCommandType.KoeTransform, KoeTransform);
        }
        if (result)
        {
            result = TryExecute(PCommandType.VariantIspoln, VariantIspoln);
            if (result) {
                result = TryExecute(PCommandType.TimeIntegr, TimeIntegr);
                if (result) {
                    result = TryExecute(PCommandType.DeviceDate, DeviceDate);
                }
            }
        }                         
    }
    public async void TimeIntegr(byte[]? buffer) {
        Tintegr = (_commands as SetPschCommands)?.ConvertBytesToTimeIntegr(buffer?.Skip(2).Take(1).ToArray());
        _logger?.LogInformation($"{_accPoint} {nameof(PCommandType.TimeIntegr)}: Tintegr {Tintegr}");
    }
    public async void DeviceDate(byte[]? buffer) {
        var date_device = (_commands as SetPschCommands)?.ConvertBytesToDeviceDate(buffer?.Skip(1).Take(8).ToArray());
        _logger?.LogInformation($"{_accPoint} {nameof(PCommandType.DeviceDate)}: DeviceDate {date_device}");
    }
    public async void KoeTransform(byte[]? buffer) {
        var koeTransform = (_commands as SetPschCommands)?.ConvertBytesToKoeTransform(buffer);
        _logger?.LogInformation($"{_accPoint} {nameof(PCommandType.KoeTransform)}:Ktu {koeTransform?[0]} Kti{koeTransform?[1]}");

        if (koeTransform != null) {
            Ktu = koeTransform[0];
            Kti = koeTransform[1];
        }
    }
    public async void VariantIspoln(byte[]? buffer) {
        var data = (_commands as SetPschCommands)?.ConvertBytesToVariantIspoln(buffer.Skip(2).Take(2).ToArray());
        VarIspoln = data[0];
        ConstAcc = VarIspoln??6400;
        MemSize = data[1];
        _logger?.LogInformation($"{_accPoint} {nameof(PCommandType.VariantIspoln)}: variantIspoln {VarIspoln} ConstAcc {ConstAcc} MemorySize {MemSize}");
    }
    public async void CountsEnergy(byte[]? buffer) {
        var data = (_commands as SetPschCommands)?.ConvertBytesToEnergyCounts(buffer, Kt, ConstAcc??1);
        _logger?.LogInformation($"{_accPoint} {nameof(PCommandType.CountsEnergy)}: Ap {data[0]} An {data[1]} Rp {data[2]} Rn {data[3]}");

        var date = GetDate();
        if (date is null) return;
        
        if (data.Contains(Double.MinValue))
            {
            using (var context = await _dbContextFactory.CreateDbContextAsync()) {
                var parameters = new object[] {
                    CreateDbParameter("@date",date),
                    CreateDbParameter("@message",$"{nameof(SetPschDevice)} addr {_accPoint.Addr} Нет ответа счетчика"),
                    CreateDbParameter("@id", _accPoint.Id)
                };
                var response = await context.Database.ExecuteSqlRawAsync(InsertErrors, parameters);
            }
            return;
        }

        using (var context = await _dbContextFactory.CreateDbContextAsync()) {
            var parameters = new object[] {
                CreateDbParameter("@date",date),
                CreateDbParameter("@data0", data[0]),
                CreateDbParameter("@data1", data[1]),
                CreateDbParameter("@data2", data[2]),
                CreateDbParameter("@data3", data[3]),
                CreateDbParameter("@id", _accPoint.Id)
            };
            var response = await context.Database.ExecuteSqlRawAsync(InsertEnergy, parameters);
        }
    }
    public async void EnergyInstant(byte[]? buffer) {
      
        var data = (_commands as SetPschCommands).ConvertBytesToInstantEnergy(buffer);
        _logger?.LogInformation($"{_accPoint} {nameof(PCommandType.InstantEnergy)}: As {data[0]} U12 {data[1]} U23 {data[2]} U31 {data[3]}");

        using (var context = await _dbContextFactory.CreateDbContextAsync()) 
        {
             var parameters = new object[] {
                CreateDbParameter("@date", DateTime.Now),
                CreateDbParameter("@data0", data[0]),
                CreateDbParameter("@data1", data[1]),
                CreateDbParameter("@data2", data[2]),
                CreateDbParameter("@data3", data[3]),
                CreateDbParameter("@id", _accPoint.Id)
            };
            var response = await context.Database.ExecuteSqlRawAsync(UpdateInstant, parameters);
        }        
    }
    public DateTime? GetDate() {
        var result = DateTime.Now;
        if (result.Minute >= 53 && result.Minute <= 59) {
            if (lastDbExec is null || !lastDbExec.Value.Hour.Equals(result.Hour)) {
                lastDbExec = result;
                return new DateTime(result.Year, result.Month, result.Day, result.Hour, 56, 0);
            }
        }
        return null;
    }
}
public class SetPschCommands : ModelCommands
{
    public SetPschCommands()
    {
        _commands.Add(PCommandType.GetStatus, new PCommandContext(PCommandType.GetStatus, new byte[1], 4));
        _commands.Add(PCommandType.SetPassword, new PCommandContext(PCommandType.SetPassword, new byte[] { 0x01}, 4));
        _commands.Add(PCommandType.VariantIspoln, new PCommandContext(PCommandType.VariantIspoln, new byte[] {0x08, 0x12}, 6));
        _commands.Add(PCommandType.GetSerialNumber, new PCommandContext(PCommandType.GetSerialNumber, new byte[] { 0x08, 0}, 10));
        _commands.Add(PCommandType.KoeTransform, new PCommandContext(PCommandType.KoeTransform, new byte[] { 0x08, 0x02}, 13));
        _commands.Add(PCommandType.DeviceDate, new PCommandContext(PCommandType.DeviceDate, new byte[] {0x04, 0}, 11));
        _commands.Add(PCommandType.TimeIntegr, new PCommandContext(PCommandType.TimeIntegr, new byte[] {0x08, 0x6}, 5));
        _commands.Add(PCommandType.CountsEnergy, new PCommandContext(PCommandType.CountsEnergy, new byte[] {0x0A, 0, 0, 0, MaskaOtveta, 0}, GetCountEnergyReadBytes()));
        _commands.Add(PCommandType.InstantEnergy, new PCommandContext(PCommandType.InstantEnergy, new byte[] {0x08, 0x23, 0x15, 0, 0, 0, 0, 0, 0, 0xE0, 0, 0x01},20));
        _commands.Add(PCommandType.CurrentPointer, new PCommandContext(PCommandType.CurrentPointer, new byte[] {0x08, 0x04}, 10));
        _commands.Add(PCommandType.ReadFromMemory, new PCommandContext(PCommandType.ReadFromMemory, new byte[] { 0x06, 0x03 }, 11));
    }
    public double[] ConvertBytesToKoeTransform(byte[]? buffer) 
    {
        if (buffer is null) {
            throw new NullReferenceException();
        }
        var result = new double[2] { Double.MinValue, Double.MinValue };
        for (var i = 0; i < result.Length; i++) {
            var out1 = buffer[1 + 2 * i] * 256 + buffer[2 + 2 * i];
            result[i] = (out1 == 0xFFFF) ? 0 : out1;
        }
        return result;
    }
    private int GetCountEnergyReadBytes()
    {
        byte mask = MaskaOtveta;
        int j = 0;
        for (int i = 1; i < 9; i++)
        {
            var tmpMO = (byte)(mask >> 1 << 1);
            if (mask - tmpMO == 1) { j++; }
            mask = (byte)(mask >> 1);
        }
        return j * 4 + 3;
    }
    const byte MaskaOtveta = 0x0f;

    public string ConvertBytesToSerialNumber(byte[]? buffer) {
        if (buffer is null) {
            throw new NullReferenceException();
        }
        var result = BitConverter.ToUInt32(buffer.Reverse().ToArray());
        return result.ToString();
    }

    public int? ConvertBytesToTimeIntegr(byte[]? buffer) {
        if (buffer is null) {
            throw new NullReferenceException();
        }
        var result = (int)buffer[0];
        if (result != 60 && result != 30) 
        {
            throw new ReadException("Invalid reads TimeIntegr");
        }
        return result;
    }
    public int?[] ConvertBytesToVariantIspoln(byte[]? buffer) {
        if (buffer is null) {
            throw new NullReferenceException();
        }
        var result = new int?[2];
        var myBA = new BitArray(buffer.Take(1).ToArray());
        result[0] = ((myBA[3] ? 1 : 0) * 8 + (myBA[2] ? 1 : 0) * 4 + (myBA[1] ? 1 : 0) * 2 + (myBA[0] ? 1 : 0)) switch {
            0 => 5000,
            1 => 25000,
            2 => 1250,
            3 => 6250,
            4 => 500,
            5 => 250,
            _ => 6400
        };
        result[1] = (buffer[1] >> 4) switch {
            0 => 8191,
            1 => 8191,
            3 => 4095,
            5 => 4095,
            6 => 8191,
            7 => 8191,
            8 => 8191,
            11 => 8191,
            13 => 8191,
            16 => 8191,
            _ => 1023
        };
        return result;
    }
  
    public DateTime? ConvertBytesToDeviceDate(byte[]? buffer) {
        if (buffer is null) {
            throw new NullReferenceException();
        }
        var data = buffer.Select(p => Convert.ToInt16(p.ToString("X"))).ToArray();
        return new DateTime(data[6], data[5], data[4], data[2], data[1], data[0]);
    }
    public ValueTuple<byte[], DateTime>? ConvertBytesToCurrentPointer(byte[]? buffer) {
        if (buffer is null) {
            throw new NullReferenceException();
        }
      
        var tmp = (byte)((byte)(buffer[0] << 1) >> 1);
        if (buffer[0] - tmp > 0) {
            buffer[0] = tmp;
        }
       
        var data = buffer.Take(5).Select(p => Convert.ToInt16(p.ToString("X"))).ToArray();
        return ValueTuple.Create(buffer.Skip(5).Take(2).ToArray(), new DateTime((data[4]+2000), data[3], data[2], data[1], data[0], 0));
    }
    public byte[] ConvertBytesToMemoryData(byte[]? buffer) {
        if (buffer is null) {
            throw new NullReferenceException();
        }
        return buffer.Skip(1).ToArray();
    }
    public ValueTuple<double[],bool> ConvertBytesToPowerData(byte[]? buffer, double kt = 1, int const_acc = 1,int tIntegr = 60) {
        if (buffer is null) {
            throw new NullReferenceException();
        }
        
        var result = new ValueTuple<double[],bool>(new double[4] { buffer[0] * 256 + buffer[1], buffer[2] * 256 + buffer[3], buffer[4] * 256 + buffer[5],buffer[6] * 256 + buffer[7]},false);
      
        for(var i=0;i < result.Item1.Length;i++ )
        {
            result.Item2 = result.Item1[i] >= 0x8000;
            result.Item1[i] = (result.Item2)? (result.Item1[i] - 0x8000) : (result.Item1[i] * 60 * kt / (2 * const_acc * tIntegr));
        }
        return result;
    }
    public double[] ConvertBytesToEnergyCounts(byte[]? buffer, double kt = 1,int const_acc=1) {
        if (buffer is null) {
            throw new NullReferenceException();
        }
        var result = new double[4] {Single.MinValue, Single.MinValue, Single.MinValue, Single.MinValue };
        for (int i = 0; i < 4; i++) {
            result[i] = (((double)(buffer[i * 4 + 1] * 256 * 256 * 256 + buffer[i * 4 + 2] * 256 * 256 + buffer[i * 4 + 3] * 256 + buffer[i * 4 + 4]) / (2 * const_acc)) * kt);
        }
        return result;
    }
    public Single[] ConvertBytesToInstantEnergy(byte[]? buffer) {
        if (buffer is null) {
            throw new NullReferenceException();
        }
        var result = new Single[4] { Single.MinValue, Single.MinValue, Single.MinValue, Single.MinValue };

        if (!(buffer[4] == 0x80 && buffer[5] == 0x7F)) {
            result[0] = Math.Abs(BitConverter.ToSingle(buffer.Skip(2).Take(4).ToArray(), 0));
        }

        if (!(buffer[8] == 0x80 && buffer[9] == 0x7F)) {
            result[1] = BitConverter.ToSingle(buffer.Skip(6).Take(4).ToArray(), 0);
        }

        if (!(buffer[12] == 0x80 && buffer[13] == 0x7F)) {
            result[2] = BitConverter.ToSingle(buffer.Skip(10).Take(4).ToArray(), 0);
        }

        if (!(buffer[16] == 0x80 && buffer[17] == 0x7F)) {
            result[3] = BitConverter.ToSingle(buffer.Skip(14).Take(4).ToArray(), 0);
        }
        return result;
    }
}
