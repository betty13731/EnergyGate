namespace EnergyGate.Common.Abstractions;
public interface IDbOptions
{
    string GetConnectionString();

    Task<ObjectStatus> GetServerStatus();
}

