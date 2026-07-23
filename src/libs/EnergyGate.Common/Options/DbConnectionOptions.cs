using EnergyGate.Common.Abstractions;
namespace EnergyGate.Common.Options;
public class DbConnectionOptions: IDbOptions
{
    public string? Server { get; set; } = "192.168.215.5";
    public string? User { get; set; } = "sysdba";
    public string? Password { get; set; } = "Masterkey123!!!";
    public string? Database { get; set; } = "askpe";   
    public string GetConnectionString() 
    {
        return $"server={Server};user={User};database={Database};password={Password};sslmode=Disabled;default command timeout=60;";
    }
    public async Task<ObjectStatus> GetServerStatus()
    {
        var replyStatus = await NetExtensions.GetIPStatus(Server ?? "192.168.215.5");
        return replyStatus;
    }
}
