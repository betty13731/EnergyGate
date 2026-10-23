using EnergyGate.Common.Abstractions;

namespace EnergyGate.Common.Options;

/// <summary>Настройки подключения к БД структуры и архивов Steampower.</summary>
public class ArchiveDbOptions : IDbOptions
{
    public string? Server { get; set; } = "192.168.150.146";
    public string? User { get; set; } = "asutpEnergy";
    public string? Password { get; set; } = "Masterkey1!";
    public string? Database { get; set; } = "askpe";
    public int Port { get; set; } = 3306;
    public string CharacterSet { get; set; } = "cp1251";
    public string ServerVersion { get; set; } = "8.0.46";

    public string GetConnectionString() =>
        $"server={Server};port={Port};user={User};database={Database};password={Password};characterset={CharacterSet};";

    public Task<ObjectStatus> GetServerStatus() =>
        NetExtensions.GetIPStatus(Server ?? string.Empty);
}
