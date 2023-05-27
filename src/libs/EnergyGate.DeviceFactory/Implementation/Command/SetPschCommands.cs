using EnergyGate.DeviceFactory.Abstractions.Base;
using EnergyGate.Exceptions;
using System.Collections;
using EnergyGate.Common.Enums;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;

namespace EnergyGate.DeviceFactory.Implementation.Command;
public class SetPschCommands:ModelCommands
{
    public SetPschCommands() : 
        base(PointsFamily.SetPsh, new PointCommandContext[]
        {
            new PointCommandContext(PointCommandType.GetStatus, new byte[1], 4),
            new PointCommandContext(PointCommandType.SetPassword, new byte[] { 0x01 }, 4),
            new PointCommandContext(PointCommandType.VariantIspoln, new byte[] { 0x08, 0x12 }, 6),
            new PointCommandContext(PointCommandType.GetSerialNumber, new byte[] { 0x08, 0 }, 10),
            new PointCommandContext(PointCommandType.KoeTransform, new byte[] { 0x08, 0x02 }, 13),
            new PointCommandContext(PointCommandType.DeviceDate, new byte[] { 0x04, 0 }, 11),
            new PointCommandContext(PointCommandType.TimeIntegr, new byte[] { 0x08, 0x6 }, 5),
            new PointCommandContext(PointCommandType.CountsEnergy, new byte[] { 0x0A, 0, 0, 0, MaskaOtveta, 0 }, GetCountEnergyReadBytes()),
            new PointCommandContext(PointCommandType.InstantEnergy, new byte[] { 0x08, 0x23, 0x15, 0, 0, 0, 0, 0, 0, 0xE0, 0, 0x01 }, 20),
            new PointCommandContext(PointCommandType.U1Energy, new byte[] { 0x08, 0x23, 0x15, 0, 0, 0, 0, 0, 0, 0xE0, 0, 0x01 }, 20),
            new PointCommandContext(PointCommandType.CurrentPointer, new byte[] { 0x08, 0x04 }, 10),
            new PointCommandContext(PointCommandType.ReadFromMemory, new byte[] { 0x06, 0x03 }, 11)
        }) { }

    public double[] ConvertBytesToKoeTransform(byte[]? buffer) {
        var result = new double[2] { double.MinValue, double.MinValue };
        for (var i = 0; i < result.Length; i++) {
            var out1 = buffer[1 + 2 * i] * 256 + buffer[2 + 2 * i];
            result[i] = out1 == 0xFFFF ? 0 : out1;
        }
        return result;
    }
    const byte MaskaOtveta = 0x0f;
    private static int GetCountEnergyReadBytes() {
        byte mask = MaskaOtveta;
        int j = 0;
        for (int i = 1; i < 9; i++) {
            var tmpMO = (byte)(mask >> 1 << 1);
            if (mask - tmpMO == 1) { j++; }
            mask = (byte)(mask >> 1);
        }
        return j * 4 + 3;
    } 

    public string ConvertBytesToSerialNumber(byte[]? buffer) {       
        var result = BitConverter.ToUInt32(buffer.Reverse().ToArray());
        return result.ToString();
    }

    public int? ConvertBytesToTimeIntegr(byte[]? buffer) {       
        var result = (int)buffer[0];
        if (result != 60 && result != 30) {
            throw new ReadException("Invalid reads TimeIntegr");
        }
        return result;
    }
    public int?[] ConvertBytesToVariantIspoln(byte[]? buffer) {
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
        var data = buffer?.Select(p => Convert.ToInt16(p.ToString("X"))).ToArray();
        if (data[6] < 2000)
        {
            data[6] +=2000;
        }
        return new DateTime(data[6], data[5], data[4], data[2], data[1], data[0]);
    }
    public (byte[], DateTime) ConvertBytesToCurrentPointer(byte[]? buffer) {       
        var tmp = (byte)((byte)(buffer[0] << 1) >> 1);
        if (buffer[0] - tmp > 0) {
            buffer[0] = tmp;
        }

        var data = buffer.Take(5).Select(p => Convert.ToInt16(p.ToString("X"))).ToArray();
        return (buffer.Skip(5).Take(2).ToArray(), new DateTime(data[4] + 2000, data[3], data[2], data[1], data[0], 0));
    }
   
    public (double[], bool) ConvertBytesToPowerData(byte[]? buffer, double kt = 1, int const_acc = 1, int tIntegr = 60) {
        var result = (new double[4] { buffer[0] * 256 + buffer[1], buffer[2] * 256 + buffer[3], buffer[4] * 256 + buffer[5], buffer[6] * 256 + buffer[7] }, false);

        for (var i = 0; i < result.Item1.Length; i++) {
            result.Item2 = result.Item1[i] >= 0x8000;
            result.Item1[i] = (result.Item2 ? result.Item1[i] - 0x8000: result.Item1[i]) * 60 * kt / (2 * const_acc * tIntegr);
        }
        return result;
    }
}