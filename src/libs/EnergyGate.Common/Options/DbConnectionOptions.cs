using EnergyGate.Common.Abstractions;
namespace EnergyGate.Common.Options;

/// <summary>Настройки основной БД приборов, портов и показаний.</summary>
public class DbConnectionOptions: IDbOptions
{
    public string? Server { get; set; } = "192.168.215.5";
    public string? User { get; set; } = "sysdba";
    public string? Password { get; set; } = "Masterkey123!!!";
    public string? Database { get; set; } = "askpe";   
    public int Port { get; set; } = 3306;
    public string ServerVersion { get; set; } = "8.0.46";
    public string GetConnectionString() 
    {
        return $"server={Server};port={Port};user={User};database={Database};password={Password};sslmode=Disabled;default command timeout=60;";
    }
    public async Task<ObjectStatus> GetServerStatus()
    {
        var replyStatus = await NetExtensions.GetIPStatus(Server ?? "192.168.215.5");
        return replyStatus;
    }
}
