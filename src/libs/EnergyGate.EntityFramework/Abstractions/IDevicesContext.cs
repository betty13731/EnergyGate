using EnergyGate.Domen;
using Microsoft.EntityFrameworkCore;

namespace EnergyGate.EntityFramework.Abstractions;

public interface IDevicesContext
{
    DbSet<VirtualPort> VirtualPorts { get; set; }
    DbSet<AccPoint> AccPoints { get; set; }
    DbSet<DevType> DevTypes { get; set; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = new CancellationToken());
    IDevicesQueries DevicesQueries { get; }
}
public interface IDevicesQueries {
    void SetDbContext(DevicesContext dbContext);

    Task<IEnumerable<VirtualPort>?> GetPortsByIp(string ip = "",CancellationToken cancellationToken = new CancellationToken());
    Task<IEnumerable<VirtualPort>?> GetPortsByType(TypeVirtualPort type = TypeVirtualPort.UNKNOWN, CancellationToken cancellationToken = new CancellationToken());
}
