using EnergyGate.Domen;
using Microsoft.EntityFrameworkCore;

namespace EnergyGate.EntityFramework;

public interface IApplicationContext
{
    public DbSet<ComPorts> ComPorts { get; set; }
    public DbSet<Devices> Devices { get; set; }
    public DbSet<Errors> Errors { get; set; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = new CancellationToken());
}
