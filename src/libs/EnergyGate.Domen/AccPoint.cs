using System.ComponentModel.DataAnnotations.Schema;
using System.ComponentModel.DataAnnotations;
using System.IO.Ports;
using System.Text;

namespace EnergyGate.Domen;

[Table("devices")]
public class AccPoint
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    [Column("device_id")]
    public int Id { get; set; }
    public string Caption { get; set; }
    public int Addr { get; set; }
    [Column("com_port")]
    public string VirtualPortName { get; set; } = "COM0";
    public int Speed { get; set; } = 9600;
    public Parity Parity { get; set; } = Parity.None;
    public string? Password { get; set; } = "000000";
    public float Ktu { get; set; }
    public float Kti { get; set; }
    public bool K_use_db { get; set; } = false;
    public float Klf { get; set; }
    public uint? Order { get; set; }
    public float Cnst { get; set; }
    [Column("var")]
    public int VariantIspoln { get; set; }    
    public bool U1 { get; set; }=false;
    public float? K { get; set; }
    public string? Data { get; set; }
    [Column("dev_type")]
    public int DevTypeId { get; set; } = 1;  
    public bool Auto { get; set; } = true;
    public bool Stop_dev { get; set; } = false;
    public bool Active { get; set; } = true;
    [Column("devicedatetime")]
    public DateTime? DeviceDate { get; set; }
    [Column("logdatetime")]
    public DateTime? LogDate { get; set; }
    public int? Dev_cnst { get; set; }
    [Column("comId")]
    public int VirtualPortId { get; set; }
    public bool IsHexPass { get; set; }
    [Column("lastpowerdatetime")]
    public DateTime? LastPowerDate { get; set; }

    public virtual DevType DevTypes { get; set; }
    public virtual VirtualPort VirtualPorts { get; set; }
    public virtual List<Param> Params { get; set; }
    public virtual bool IsLinePhaseVoltage => Params.Where(a => a.tag_id.Equals(9)).Any();
    public virtual bool IsInstantValues => Params.Where(a => a.tag_id.Equals(10)).Any();
    public override string ToString()
    {
        return $"{VirtualPorts} {nameof(AccPoint)} {DevTypes} Id/Addr [{Id}/{Addr} {Caption}]";
    }
    private byte[]? _addrArr;
    public byte[]? AddrArr 
    {
        get
        {
            if (_addrArr is null)
            {
                var numBytes = 1;
                var bytes = BitConverter.GetBytes(Addr).ToArray();
                if (DevTypeId.Equals(3))
                {
                    numBytes = 4;
                    bytes = bytes.Take(numBytes).Reverse().ToArray();
                }
                else
                {
                    bytes = bytes.Take(numBytes).ToArray();
                }
                
                _addrArr = new byte[numBytes];
                Array.Copy(bytes, _addrArr, bytes.Length);
            }
            return _addrArr;
        }    
    }
    public byte[]? GetPassword()
    {
        byte[]? result;
        if (IsHexPass)
        {
            result = Encoding.UTF8.GetBytes(Password);
        }
        else
        {
            result  = Password.Select(ch =>
                 Convert.ToByte(Char.GetNumericValue(ch))
            ).ToArray();
        }
        return result;
    }
}