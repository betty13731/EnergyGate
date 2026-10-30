namespace EnergyGate.Common.Abstractions;

/// <summary>Предоставляет параметры подключения к базе данных и проверку ее доступности.</summary>
public interface IDbOptions
{
    string GetConnectionString();

    Task<ObjectStatus> GetServerStatus();
}

