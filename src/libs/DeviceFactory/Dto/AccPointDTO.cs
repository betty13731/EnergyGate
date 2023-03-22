using System.IO.Ports;

namespace EnergyGate.DeviceFactory.Model;
public class AccPointDTO
{
    public int Id { get; set; }
    public string Caption { get; set; }
    public int Addr { get; set; }
    public string VirtualPortName { get; set; } = "COM0";
    public int Speed { get; set; } = 9600;
    public Parity Parity { get; set; } = Parity.None;
    public string Password { get; set; } = "000000";
    public float Ktu { get; set; }
    public float Kti { get; set; }
    public char K_use_db { get; set; } = 'N';
    public float Klf { get; set; }
    public uint? Order { get; set; }
    public float Cnst { get; set; }
    public int VariantIspoln { get; set; }
    public int U1 { get; set; }
    public float? K { get; set; }
    public string? Data { get; set; }
    public int ModelId { get; set; } = 1;
    public char Auto { get; set; } = 'w';
    public char Stop_dev { get; set; } = 'n';
    public char Active { get; set; } = 'y';
    public DateTime? DeviceDate { get; set; }
    public DateTime? LogDate { get; set; }
    public int? Dev_cnst { get; set; }
    public int VirtualPortId { get; set; }
    public override string ToString()
    {
        return $"Id/Addr: {Id}/{Addr} {Caption}";
    }
    private byte[]? _addr;
    public byte[] GetAddr() 
    {
        if (_addr == null)
        {
            var bytes = BitConverter.GetBytes(Addr);
            _addr = (bytes.Length > 2) ? new byte[6] : new byte[2]; 
            Array.Reverse(bytes);
            Array.Copy(bytes,_addr, _addr.Length);
        }
        return _addr;
    }
}