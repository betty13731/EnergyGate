using EnergyGate.DeviceFactory.Abstractions.Base;
using System.Collections;
using EnergyGate.Common.Enums;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;


namespace EnergyGate.DeviceFactory.Implementation.Command;
public class Mercury230Commands : ModelCommands
{
    public Mercury230Commands() : 
        base(PointsFamily.Mercury230, new PointCommandContext[]
       { 
             new PointCommandContext(PointCommandType.GetStatus, new byte[1], 4),
             new PointCommandContext(PointCommandType.DisableInit, new byte[1] { 0x02 }, 4),
             new PointCommandContext(PointCommandType.SetPassword, new byte[] { 0x01, 0x01 }, 4),
             new PointCommandContext(PointCommandType.VariantIspoln, new byte[] { 0x08, 0x01 }, 19),
             new PointCommandContext(PointCommandType.DeviceDate, new byte[] { 0x04, 0 }, 11),
             new PointCommandContext(PointCommandType.KoeTransform, new byte[] { 0x08, 0x02 }, 7),
             new PointCommandContext(PointCommandType.CountsEnergy, new byte[] { 0x05, 0, 0 }, 19),
             new PointCommandContext(PointCommandType.CurrentPointer, new byte[] { 0x08, 0x13 }, 12),
             new PointCommandContext(PointCommandType.ReadFromMemory, new byte[] { 0x06 }, 33)
        }) { }

    public byte[] ConvertBytesToMemoryData(byte[]? buffer) {
        if (buffer is null) {
            throw new NullReferenceException();
        }
        return buffer.Skip(1).ToArray();
    }
    public (double[], bool) ConvertBytesToPowerData(byte[]? buffer, double kt = 1, int const_acc = 1, int tIntegr = 60) {
        if (buffer is null) {
            throw new NullReferenceException();
        }

        var result = (new double[4] { double.MinValue, double.MinValue, double.MinValue, double.MinValue }, false);
        {
            var bad = (byte)(buffer[2] >> 1);
            var tmp = (byte)((byte)(bad >> 1) << 1);
            result.Item2 = bad - tmp == 0 ? false : true;
        }
        for (var i = 0; i < result.Item1.Length; i++) {
            var out1 = buffer[8 + i * 2] * 256 + buffer[7 + i * 2];
            result.Item1[i] = out1 == 0xFFFF ? 0 : (double)out1 * 60 * kt / (2 * const_acc * tIntegr);
        }
        return result;
    }
    public (byte[], DateTime)? ConvertBytesToCurrentPointer(byte[]? buffer) {
        if (buffer is null) {
            throw new NullReferenceException();
        }
        if (buffer.Skip(3).Take(5).Select(p => (int)p).ToArray().Sum() == 0) {
            throw new ArgumentException("Не сформирована запись архива после выключения!");
        }
        var data = buffer?.Skip(3).Take(5).Select(p => Convert.ToInt16(p.ToString("X"))).ToArray();
        if (data[4] < 2000)
        {
            data[4] += 2000;
        }
        return ((new byte[] { 0 }).Concat(buffer?.Take(2)).ToArray(), new DateTime(data[4], data[3], data[2], data[0], data[1], 0));
    }
    public double[] ConvertBytesToKoeTransform(byte[]? buffer) {
        if (buffer is null) {
            throw new NullReferenceException();
        }
        var result = new double[2] { double.MinValue, double.MinValue };
        for (var i = 0; i < result.Length; i++) {
            var out1 = buffer[1 + 2 * i] * 256 + buffer[2 + 2 * i];
            result[i] = out1 is 0xFFFF ? 0 : out1;
        }

        return result;
    }
    public int?[] ConvertBytesToVariantIspoln(byte[]? buffer) {
        if (buffer is null) {
            throw new NullReferenceException();
        }
        var result = new int?[3];
        var myBA = new BitArray(buffer.Skip(2).Take(1).ToArray());
        result[0] = ((myBA[3] ? 1 : 0) * 8 + (myBA[2] ? 1 : 0) * 4 + (myBA[1] ? 1 : 0) * 2 + (myBA[0] ? 1 : 0)) switch {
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
    public string ConvertBytesToSerialNumber(byte[]? buffer) {
        if (buffer is null) {
            throw new NullReferenceException();
        }
        var result = buffer.Select(_byte => _byte.ToString());
        return string.Join("", result);
    }

    public DateTime? ConvertBytesToDeviceDate(byte[]? buffer) {
        if (buffer is null)
        {
            throw new NullReferenceException();
        }
       
        try
        {
            var data = buffer.Select(p => Convert.ToInt16(p.ToString("X"))).ToArray();       
            return new DateTime(data[6]+2000, data[5], data[4], data[2], data[1], data[0]);
        }
        catch (Exception ex) { return DateTime.Now; }
    }
}