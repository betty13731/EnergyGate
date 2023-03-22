namespace EnergyGate.Common.Options;
public class DbConnectionOptions
{
    public string Server { get; set; }
    public string User { get; set; }
    public string Password { get; set; }
    public string Database { get; set; }
   
    public string GetConnectionString() 
    {
        return $"server={Server};user={User};database={Database};password={Password};default command timeout=60;";
    }
}
