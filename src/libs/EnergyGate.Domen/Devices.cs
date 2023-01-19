using System.ComponentModel.DataAnnotations.Schema;
using System.ComponentModel.DataAnnotations;

namespace EnergyGate.Domen;

[Table("devices")]
public class Devices
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int DeviceId { get; set; }
    public string? Caption { get; set; }
    public int Addr { get; set; }
    public string? Com_Port { get; set; } = "COM0";
    public int Speed { get; set; } = 9600;
    public string Parity { get; set; } = "Odd";
    public string Password { get; set; } = "000000";
    public float Ktu { get; set; }
    public float Kti { get; set; }
    public char K_use_db { get; set;}
    public float Klf { get; set; }
    public int Order { get; set; }
    public float Cnst { get; set; }
    public int Var { get; set; }
    public int U1 { get; set; }
    public float K { get; set; }
    public string? Data { get; set; }
    public int Dev_type { get; set; }
    public char Auto { get; set; }
    public char Stop_dev { get; set; }
    public char Active { get; set; }
    public DateTime Devicedatetime { get; set; }
    public DateTime Logdatetime { get; set; }
    public int Dev_cnst { get; set; }
}