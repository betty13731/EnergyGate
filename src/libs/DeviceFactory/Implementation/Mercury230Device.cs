using EnergyGate.DeviceFactory.Abstractions;
using EnergyGate.EntityFramework;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using EnergyGate.Domen;
using System.Collections;
using System.Data;

namespace EnergyGate.DeviceFactory.Implementation;

public class Mercury230Device : AccPointDevice
{
    private DateTime? lastDbExec;
    private ValueTuple<byte[], DateTime>? lastPointer;
    private byte[]? lastData;
   
    private int? m_offset=0;
    public Mercury230Device(AccPoint accPoint, ModelCommands commands, IVirtualPortConnect serialConnect, IDbContextFactory<PointDataContext> contextFactory, ILogger<IBaseDevice> logger) : 
        base(accPoint, commands, contextFactory, serialConnect, logger) { }
    
    public override Task<bool> GetLiveDataAsync(CancellationToken Cancel = default)
    {
        if (_accPoint.Stop_dev) {
            Status = !_accPoint.Stop_dev;
            Task<bool>.FromResult(Status);
        }
        if (Init())
        {
            Status = TryExecute(PCommandType.CountsEnergy, CountsEnergy);
            if (Status)
            {
                var result = TryExecute(PCommandType.DisableInit, GetStatus);
            }                
        }
        return Task<bool>.FromResult(Status);
    }
    public override Task<bool> GetHistoryDataAsync(CancellationToken Cancel = default) {
        if (Init()) {
            if (IsHistory.HasValue && Status)
            {
                if (IsHistory.HasValue && Status) {
                    if (IsHistory.Value) {
                        DoPower();
                    }
                }
                else if (!IsHistory.Value) 
                {
                    DoPowerStored();
                }
            }
        }
        return Task<bool>.FromResult(Status);
    }
    public async void DoPower() {
        var result = TryExecute(PCommandType.CurrentPointer, GetCurrentPointer);
        if (!result) { return; }      

        result = TryExecute(PCommandType.ReadFromMemory, DataFromMemory, lastPointer?.Item1.Concat(new byte[] { 0x0f }).ToArray());
        if (!result) { return; }
        Tintegr = (int)lastData[7];

        var _T_integr_old = 0;
        var _dateBeg = _accPoint.LastPowerDate?.AddMinutes((double)(Tintegr + ((Tintegr == _T_integr_old || _T_integr_old == 0) ? Tintegr : _T_integr_old)));
        DateTime? m_arxDate;
        //Проверяем дату первой записи
        try 
        {
            var data = lastData.Skip(2).Take(5).Select(p => Convert.ToInt16(p.ToString("X"))).ToArray();
            m_arxDate = new DateTime(2000 + data[4], data[3], data[2], data[0], data[1], 0);
        }
        catch (Exception ex)
        {
            return;
        }
        //  если запись существует и совпадает дата расчетная с датой архива или данные уже в архиве есть, то возврат
        if (m_arxDate.Equals(lastPointer?.Item2) || _dateBeg > lastPointer?.Item2) {
            return;
        }
      
        //расчет смещения для _dateBeg кол-во часовых записей
        {
            var _offset = (int?)((TimeSpan)(lastPointer?.Item2 - _dateBeg)).TotalMinutes / Tintegr;
            _offset = m_offset - _offset;
            // это уже адрес для первой записи профиля
            {
                var lastAddr = _offset * 0x10;
                if (_offset < 0) {
                    lastAddr = (MemSize + 1 + _offset) * 0x10;
                }
                byte first = 0x03;
                if (lastAddr / 0x10 > 0xfff) {
                    first = (byte)(0x80 + (int)lastPointer?.Item1[0]);
                }
                var tmp = new byte[] { first,(byte)(lastAddr / 256), (byte)(lastAddr % 256) };
                Array.Copy(tmp ,  lastPointer?.Item1, 3);
            }
        }
        var records = new List<Tuple<DateTime?, bool, double[]>>();
        //начало цикла
        var lastDate = _dateBeg;
        var isBad = false;
        while (lastDate <= lastPointer?.Item2) 
        {
            // если пустая дата, то счетчик был выключен
            Status = TryExecute(PCommandType.ReadFromMemory, DataFromMemory, lastPointer?.Item1.Concat(new byte[] { 0x0f }).ToArray());

            if (lastData.Skip(1).Take(6).Select(p => (int)p).Sum().Equals(0)) {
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
                catch (Exception ex) {
                    Console.WriteLine(ex.Message);
                }
                //  если запись существует и совпадает дата расчетная с датой архива 
                if (m_arxDate == lastDate) {
                    // признак неполного среза
                  
                    var data = (_commands as Mercury230Commands)?.ConvertBytesToPowerData(lastData, Kt, ConstAcc ?? 1, Tintegr ?? 60);
                    isBad = data.Value.Item2;
                    records.Add(Tuple.Create(lastDate?.AddMinutes((double)-Tintegr), data.Value.Item2, data.Value.Item1));
                    _logger?.LogInformation($"{_accPoint} {nameof(PCommandType.ReadFromMemory)}: Date {lastDate} Ap {data.Value.Item1[0]} An {data.Value.Item1[1]} Rp {data.Value.Item1[2]} Rp {data.Value.Item1[3]}  ");

                }
            }
            if (records.Count > 50) 
            {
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

            if (Status && !isBad) {

                lastDate = lastDate?.AddMinutes((double)Tintegr);
                GetNewAddress();
                continue;
            }
            break;
        } 
    }
    public async void DataFromMemory(byte[]? buffer) {
        lastData = (_commands as Mercury230Commands)?.ConvertBytesToMemoryData(buffer);
        _logger?.LogInformation($"{_accPoint} {nameof(PCommandType.ReadFromMemory)}: Addr {Convert.ToHexString(lastPointer?.Item1)} Buffer {Convert.ToHexString(buffer)} Array {Convert.ToHexString(lastData)}");
    }
    private void GetNewAddress() {
        var lastAddr = BytesToAddress(lastPointer?.Item1.Skip(1).ToArray()) * 0x10 + 0x10;
        if (lastAddr > MemSize * 0x10) {
            lastAddr = 0;
        }// переполнение
        Array.Copy(new byte[] { 0x03, (byte)(lastAddr / 256), (byte)(lastAddr % 256) }, lastPointer?.Item1,3);
        //lastPointer?.Item1.SetValue(0x03, 0);
        //lastPointer?.Item1.SetValue((byte)(lastAddr / 256), 1);
        //lastPointer?.Item1.SetValue((byte)(lastAddr % 256), 2);
        if (lastAddr / 0x10 > 0xfff) {
            lastPointer?.Item1.SetValue((byte)(0x80 + (int)lastPointer?.Item1[0]),0);
        }
    }
    public async void GetCurrentPointer(byte[]? buffer) {
        lastPointer = (_commands as Mercury230Commands)?.ConvertBytesToCurrentPointer(buffer?.Skip(1).ToArray());
        // 17 бит адреса + признак памяти 3       
        lastPointer?.Item1.SetValue(0x03, 0);
        m_offset = BytesToAddress(lastPointer?.Item1.Skip(1).ToArray());
        if (m_offset > 0xfff) {
            lastPointer?.Item1.SetValue((byte)(0x80 + (int)lastPointer?.Item1[0]), 0);
        }
        { 
            var lastAddr = BytesToAddress(lastPointer?.Item1.Skip(1).ToArray()) * 0x10; // последний записанный адрес
            lastPointer?.Item1.SetValue((byte)(lastAddr / 256), 1);
            lastPointer?.Item1.SetValue((byte)(lastAddr % 256), 2);
        }
    }
    public async void DoPowerStored()
    {
        using (var context = await _dbContextFactory.CreateDbContextAsync())
        {
            var parameters = new object[] { CreateDbParameter("@id", _accPoint.Id) };
            var response = await context.Database.ExecuteSqlRawAsync(PowerHistorySproc,parameters);
        }
    }
    public bool Init()
    {
        var result = TryExecute(PCommandType.GetStatus, GetStatus);

        if (Status)
        {
            result = TryExecute(PCommandType.SetPassword,null, _accPoint.GetPassword());
            if (result)
            {
                result = TryExecute(PCommandType.VariantIspoln, VariantIspoln);
                return result;
            }
        }
        return false;
    }
    public async void GetStatus(byte[]? buffer)
    {
        Status = buffer?[1] == 0;
    }
   
    public async void VariantIspoln(byte[]? buffer) {
        var serNumber = (_commands as Mercury230Commands)?.ConvertBytesToSerialNumber(buffer?.Skip(1).Take(4).ToArray());
        _logger?.LogInformation($"{_accPoint} {nameof(PCommandType.GetSerialNumber)}: SerialNumber {serNumber}");
        if (serNumber != null) {
            if (!serNumber.Equals(SerialNumber)) {
                SerialNumber = serNumber;

                var data = (_commands as Mercury230Commands)?.ConvertBytesToVariantIspoln(buffer?.Skip(11).Take(6).ToArray());
                VarIspoln = data[0];
                ConstAcc = data[1] ?? 1000;
                IsHistory = data[2] == 1;
                _logger?.LogInformation($"{_accPoint} {nameof(PCommandType.VariantIspoln)}:SerialNumber {SerialNumber} VariantIspoln {VarIspoln}  ConstAcc {ConstAcc} historyFlag {IsHistory}");

                var result = TryExecute(PCommandType.KoeTransform, KoeTransform);
            }
        }
    }
    public async void KoeTransform(byte[]? buffer)
    {
        var koeTransform = (_commands as Mercury230Commands)?.ConvertBytesToKoeTransform(buffer);
        _logger?.LogInformation($"{_accPoint} {nameof(PCommandType.KoeTransform)}:Ktu {koeTransform?[0]} Kti{koeTransform?[1]}");

        if (koeTransform is null) return;

        Ktu = koeTransform[0];
        Kti = koeTransform[1];
    }
    public async void CountsEnergy(byte[]? buffer)
    {
        var data = (_commands as Mercury230Commands)?.ConvertBytesToEnergyCounts(buffer,Kt);
        _logger?.LogInformation($"{_accPoint} {nameof(PCommandType.CountsEnergy)}: Ap {data[0]} An {data[1]} Rp {data[2]} Rn {data[3]}");

        var date = GetDate();
        if (date is null) return;
        
        if (data.Contains(Double.MinValue))
        {
            using (var context = await _dbContextFactory.CreateDbContextAsync()) {
                var parameters = new object[] {
                CreateDbParameter("@date",date),
                CreateDbParameter("@message",$"'{nameof(Mercury230Device)} addr {_accPoint.Addr} Нет ответа счетчика"),
                CreateDbParameter("@id", _accPoint.Id)
                };
                var response = await context.Database.ExecuteSqlRawAsync(InsertErrors, parameters);
            }
               
            return;
        }
        using (var context = await _dbContextFactory.CreateDbContextAsync()) {
            var parameters = new object[] {
                CreateDbParameter("@date",date),
                CreateDbParameter("@data0",data[0]),
                CreateDbParameter("@data1",data[1]),
                CreateDbParameter("@data2",data[2]),
                CreateDbParameter("@data3",data[3]),
                CreateDbParameter("@id", _accPoint.Id)
                };
            var response = await context.Database.ExecuteSqlRawAsync(InsertEnergy, parameters);
        }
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
public class Mercury230Commands : ModelCommands
{
    public Mercury230Commands()
    {     
        _commands.Add(PCommandType.GetStatus, new PCommandContext(PCommandType.GetStatus, new byte[1], 4));
        _commands.Add(PCommandType.DisableInit, new PCommandContext(PCommandType.DisableInit, new byte[1] {0x02}, 4));
        _commands.Add(PCommandType.SetPassword, new PCommandContext(PCommandType.SetPassword, new byte[] { 0x01,0x01}, 4));
        _commands.Add(PCommandType.VariantIspoln, new PCommandContext(PCommandType.VariantIspoln, new byte[] { 0x08, 0x01 }, 19));
        _commands.Add(PCommandType.DeviceDate, new PCommandContext(PCommandType.DeviceDate, new byte[] { 0x04, 0 }, 11));
        _commands.Add(PCommandType.KoeTransform, new PCommandContext(PCommandType.KoeTransform, new byte[] { 0x08, 0x02}, 7));
        _commands.Add(PCommandType.CountsEnergy, new PCommandContext(PCommandType.CountsEnergy, new byte[] { 0x05, 0, 0 }, 19));
        _commands.Add(PCommandType.CurrentPointer, new PCommandContext(PCommandType.CurrentPointer, new byte[] { 0x08, 0x13 }, 12));
        _commands.Add(PCommandType.ReadFromMemory, new PCommandContext(PCommandType.ReadFromMemory, new byte[] { 0x06 }, 18));
    }
    public byte[] ConvertBytesToMemoryData(byte[]? buffer) {
        if (buffer is null) {
            throw new NullReferenceException();
        }
        return buffer.Skip(1).ToArray();
    }
    public ValueTuple<double[], bool> ConvertBytesToPowerData(byte[]? buffer, double kt = 1, int const_acc = 1, int tIntegr = 60) {
        if (buffer is null) {
            throw new NullReferenceException();
        }

        var result = new ValueTuple<double[], bool>(new double[4] { double.MinValue, double.MinValue, double.MinValue, double.MinValue }, false);
        {
            var bad = (byte)(buffer[3] >> 1);
            var tmp = (byte)((byte)(bad >> 1) << 1);
            result.Item2 = (bad - tmp == 0) ? false : true;
        }
        for (var i = 0; i < result.Item1.Length; i++) {
            var out1 = buffer[9 + i * 2] * 256 + buffer[8 + i * 2];
            result.Item1[i] = (out1 == 0xFFFF) ? 0 : (((double)(out1) * 60 / tIntegr) / (2 * const_acc)) * kt;
        }
        return result;
    }
    public ValueTuple<byte[], DateTime>? ConvertBytesToCurrentPointer(byte[]? buffer) {
        if (buffer is null) {
            throw new NullReferenceException();
        }
        if (buffer.Skip(3).Take(5).Select(p => (int)p).ToArray().Sum() == 0)
        {
            throw new ArgumentException("Не сформирована запись архива после выключения!");
        }
        var data = buffer?.Skip(3).Take(5).Select(p => Convert.ToInt16(p.ToString("X"))).ToArray();
        return ValueTuple.Create((new byte[] {0}).Concat(buffer?.Take(2)).ToArray(), new DateTime(data[4], data[3], data[2], data[0], data[1], 0));
    }
    public double[] ConvertBytesToKoeTransform(byte[]? buffer)
    {
        if (buffer is null)
        {
            throw new NullReferenceException();
        }
        var result = new double[2] { Double.MinValue, Double.MinValue };
        for (var i = 0; i < result.Length; i++) {
            var out1 = buffer[1 + 2 * i] * 256 + buffer[2 + 2 * i];
            result[i] = (out1 is 0xFFFF) ? 0 : out1;
        }
        
        return result;
    }
    public int?[] ConvertBytesToVariantIspoln(byte[]? buffer)
    {
        if (buffer is null)
        {
            throw new NullReferenceException();
        }
        var result = new int?[3];
        var myBA = new BitArray(buffer.Skip(2).Take(1).ToArray());
        result[0] = ((myBA[3] ? 1 : 0) * 8 + (myBA[2] ? 1 : 0) * 4 + (myBA[1] ? 1 : 0) * 2 + (myBA[0] ? 1 : 0)) switch
        {
            0 => 5000,
            1 => 25000,
            2 => 1250,
            3 => 500,
            4 => 1000,
            5 => 250,
            _ => 1000
        };
        myBA = new BitArray(buffer.Skip(1).Take(1).ToArray());
        result[1] = ((myBA[3] ? 1 : 0) * 8 + (myBA[2] ? 1 : 0) * 4 + (myBA[1] ? 1 : 0) * 2 + (myBA[0] ? 1 : 0)) switch {
            0 => 5000,
            1 => 25000,
            2 => 1250,
            3 => 500,
            4 => 1000,
            5 => 250,
            _ => 1000
        };

        myBA = new BitArray(buffer.Skip(1).Take(1).ToArray());
        result[2] = myBA[5] ? 1 : 0;
        return result;
    }
   
    public double[] ConvertBytesToEnergyCounts(byte[]? buffer,double kt=0)
    {
        if (buffer is null)
        {
            throw new NullReferenceException();
        }
        var result = new double[4] {Double.MinValue, Double.MinValue, Double.MinValue, Double.MinValue };
        for (int i = 0; i < 4; i++)
        {
            var out1 = (UInt32)(buffer[i * 4 + 1] * 256 * 256 + buffer[i * 4 + 2] * 256 * 256 * 256 + buffer[i * 4 + 3] + buffer[i * 4 + 4] * 256);
            if (out1 == 0xFFFFFFFF)
            { 
                result[i] = 0;
            }
            else
            {
                result[i] = ((double)(buffer[i * 4 + 1] * 256 * 256 + buffer[i * 4 + 2] * 256 * 256 * 256 + buffer[i * 4 + 3] + buffer[i * 4 + 4] * 256)) * kt / 1000;
            }
        }
        return result;
    }
    public string ConvertBytesToSerialNumber(byte[]? buffer)
    {
        if (buffer is null)
        {
            throw new NullReferenceException();
        }
        var result = buffer.Select(_byte => _byte.ToString());
        return String.Join("",result);
    }
   
    public DateTime? ConvertBytesToDeviceDate(byte[]? buffer) {
        if (buffer is null) {
            throw new NullReferenceException();
        }
        var data = buffer.Select(p => Convert.ToInt16(p.ToString("X"))).ToArray();
        return new DateTime(data[6], data[5], data[4], data[2], data[1], data[0]);
    }
}