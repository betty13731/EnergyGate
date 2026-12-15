using EnergyGate.Common.Enums;
using System.IO.Ports;
using System.Text;
using System.Text.Json.Serialization;

namespace EnergyGate.Core.BusinessLogic.Contracts;

/// <summary>Точка учёта с параметрами прибора, связи и расчётными коэффициентами.</summary>
public class AccPointDto
{
    public int Id { get; set; }
    public string Name { get; set; }
    public int Addr { get; set; }
    public int Speed { get; set; } = 9600;
    [JsonConverter(typeof(JsonStringEnumConverter<Parity>))]
    public Parity Parity { get; set; } = Parity.None;
    public string? Password { get; set; } = "000000";
    public float Ktu { get; set; }
    public float Kti { get; set; }
    public bool K_use_db { get; set; } = false;
    public float Klf { get; set; }
    public uint? Order { get; set; }
    public float Cnst { get; set; }
    public int VariantIspoln { get; set; }
    public bool U1 { get; set; } = false;
    public float? K { get; set; }
    [JsonConverter(typeof(JsonStringEnumConverter<DataType>))]
    public DataType Data { get; set; }
    public int DevTypeId { get; set; } = 1;
    public bool Auto { get; set; } = true;
    public bool IsPoll { get; set; } = false;
    public bool Active { get; set; } = true;
    public DateTime? DeviceDate { get; set; }
    public DateTime? LogDate { get; set; }
    public int? Dev_cnst { get; set; }
    public int VirtualPortId { get; set; }
    public bool IsHexPass { get; set; }
   
    [JsonIgnore]
    public virtual PointsFamily Family => DevTypeId switch
    {
        1 => PointsFamily.SetPsh,
        2 => PointsFamily.SetPsh,
        3 => PointsFamily.Mercury201,
        4 => PointsFamily.Mercury234,
        5 => PointsFamily.Mercury230,
        6 => PointsFamily.Mercury230,
        7 => PointsFamily.Mercury234,
        8 => PointsFamily.Mercury234,
        _ => PointsFamily.None
    };
    public virtual DevTypeDto DevTypes { get; set; }
    [JsonIgnore]
    public virtual VirtualPortDto VirtualPorts { get; set; }
    public virtual List<ParamDto> Params { get; set; }
    [JsonIgnore]
    public virtual bool IsLinePhaseVoltage => Params.Where(a => a.tag_id.Equals(9)).Any();
    [JsonIgnore]
    public virtual bool IsInstantValues => Params.Where(a => a.tag_id.Equals(10)).Any();
 
    public override string ToString() => $"{Family} Id/Addr [{Id}/{Addr} {Name}]";

    private byte[]? _addrArr;
    [JsonIgnore]
    public virtual byte[]? AddrArr
    {
        get
        {
            if (_addrArr is null)
            {
                _addrArr = AddrToBytes(Addr, Family);
            }
            return _addrArr;
        }
    }
    private byte[]? AddrToBytes(int addr, PointsFamily family)
    {
        var numBytes = 1;
        var bytes = BitConverter.GetBytes(addr).ToArray();
        if (family.Equals(PointsFamily.Mercury201))
        {
            numBytes = 4;
            bytes = bytes.Take(numBytes).Reverse().ToArray();
        }
        else
        {
            bytes = bytes.Take(numBytes).ToArray();
        }
        var addrArr = new byte[numBytes];
        Array.Copy(bytes, addrArr, bytes.Length);
        return addrArr;
    }
    public byte[]? GetPassword() =>
       (byte[]?)(IsHexPass ? Encoding.UTF8.GetBytes(Password) : Password.Select(ch => Convert.ToByte(Char.GetNumericValue(ch))).ToArray());
}
