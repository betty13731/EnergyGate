using System.IO.Ports;
using System.Text;

namespace EnergyGate.Core.BusinessLogic.Contracts;
public class AccPointDto
{
    public int Id { get; set; }
    public string Name { get; set; }
    public int Addr { get; set; }
    //public string VirtualPortName { get; set; } = "COM0";
    public int Speed { get; set; } = 9600;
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
    public string? Data { get; set; }
    public int DevTypeId { get; set; } = 1;
    public bool Auto { get; set; } = true;
    public bool IsPoll { get; set; } = false;
    public bool Active { get; set; } = true;
    public DateTime? DeviceDate { get; set; }
    public DateTime? LogDate { get; set; }
    public int? Dev_cnst { get; set; }
    public int VirtualPortId { get; set; }
    public bool IsHexPass { get; set; }
   // public DateTime? LastPowerDate { get; set; }

    public virtual DevTypeDto DevTypes { get; set; }
    public virtual VirtualPortDto VirtualPorts { get; set; }
    public virtual List<ParamDto> Params { get; set; }
    public virtual bool IsLinePhaseVoltage => Params.Where(a => a.tag_id.Equals(9)).Any();
    public virtual bool IsInstantValues => Params.Where(a => a.tag_id.Equals(10)).Any();
    public virtual bool IsUpdated { get; set; } = false;
    public override string ToString() => $"{nameof(AccPointDto)} {DevTypes} Id/Addr [{Id}/{Addr} {Name}]";

    private byte[]? _addrArr;
    public virtual byte[]? AddrArr
    {
        get
        {
            if (_addrArr is null)
            {
                _addrArr = AddrToBytes(Addr, DevTypeId);
            }
            return _addrArr;
        }
    }
    private byte[]? AddrToBytes(int addr, int devType)
    {
        var numBytes = 1;
        var bytes = BitConverter.GetBytes(addr).ToArray();
        if (devType.Equals(3))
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