using Microsoft.EntityFrameworkCore;
using EnergyGate.Core.Core.Domen;
using EnergyGate.Core.DataAccess.Interfaces;

namespace EnergyGate.Core.DataAccess.Context;

/// <summary>
///  Служебный класс для работы с контекстом и соединением к БД
/// </summary>
public class DevicesContext : DbContext, IDevicesContext
{
    public DbSet<VirtualPort> VirtualPorts { get; set; }
    public DbSet<AccPoint> AccPoints { get; set; }
    public DbSet<DevType> DevTypes { get; set; }
    public DbSet<Param> Params { get; set; }
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    { }
    public DevicesContext(DbContextOptions<DevicesContext> options) :
        base(options) { }
    
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new AccPointConfiguration());
        modelBuilder.ApplyConfiguration(new VirtualPortConfiguration());
        modelBuilder.ApplyConfiguration(new DevTypeConfiguration ());
    }
    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = new CancellationToken()) =>
        base.SaveChangesAsync(cancellationToken);
}
