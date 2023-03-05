using EnergyGate.Domen;
using Microsoft.EntityFrameworkCore;

namespace EnergyGate.EntityFramework.Abstractions;

public interface IDevicesContext
{
    public DbSet<VirtualPort> VirtualPorts { get; set; }
    public DbSet<AccPoint> AccPoints { get; set; }
    public DbSet<DevType> DevTypes { get; set; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = new CancellationToken());
    public IDevicesQueries DevicesQueries { get; }
}
public interface IDevicesQueries {
    void SetDbContext(DevicesContext dbContext);

    Task<IEnumerable<VirtualPort>?> ListPorts(string ip = "",CancellationToken cancellationToken = new CancellationToken());
}
