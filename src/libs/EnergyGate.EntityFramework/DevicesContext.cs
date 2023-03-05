using Microsoft.EntityFrameworkCore;
using EnergyGate.Domen;
using Microsoft.Extensions.Logging;
using System.IO.Ports;
using EnergyGate.EntityFramework.Abstractions;

namespace EnergyGate.EntityFramework;

/// <summary>
///  Служебный класс для работы с контекстом и соединением к БД
/// </summary>
public class DevicesContext : DbContext, IDevicesContext
{
    public DbSet<VirtualPort> VirtualPorts { get; set; }
    public DbSet<AccPoint> AccPoints { get; set; }
    public DbSet<DevType> DevTypes { get; set; }
    protected readonly ILogger<IDevicesContext> _logger;

 //   public DevicesContext(IDevicesQueries queries, ILogger<IDevicesContext> logger) { _logger = logger; }
    public DevicesContext(IDevicesQueries queries, DbContextOptions<DevicesContext> options, ILogger<IDevicesContext> logger) : base(options)
    {
        DevicesQueries = queries;
        DevicesQueries.SetDbContext(this);
        _logger = logger;
    }
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder
            .Entity<VirtualPort>()
                    .HasMany(c => c.AccPoints)
            .WithOne(e => e.VirtualPorts);
           // .IsRequired();
        modelBuilder
                  .Entity<VirtualPort>()
                  .Property(e => e.TypeVirtualPort)
            .HasConversion(
                v => v.ToString(),
                v => (TypeVirtualPort)Enum.Parse(typeof(TypeVirtualPort), v));
        modelBuilder
          .Entity<AccPoint>()
                  .HasOne(c => c.DevTypes)
                  .WithMany(e=> e.AccPoints);
        modelBuilder
        .Entity<DevType>()
                .HasMany(c => c.AccPoints)
                .WithOne(e=>e.DevTypes);
        // .IsRequired();
        modelBuilder
           .Entity<AccPoint>()
           .Property(e => e.Parity)
           .HasConversion(
               v => v.ToString(),
               v => (Parity)Enum.Parse(typeof(Parity), v));
        modelBuilder
        .Entity<AccPoint>()
        .Property(e => e.K_use_db)
           .HasConversion(
               v => (v ? 'Y' : 'N'),
               v => v.Equals('N') ? false :true);
        modelBuilder
       .Entity<AccPoint>()
       .Property(e => e.Active)
          .HasConversion(
              v => (v ? 'y' : 'n'),
              v => v.Equals('n') ? false : true);
        modelBuilder
         .Entity<AccPoint>()
         .Property(e => e.Stop_dev)
            .HasConversion(
                v => (v ? 'y' : 'n'),
                v => v.Equals('n') ? false : true);
        modelBuilder
       .Entity<AccPoint>()
       .Property(e => e.Auto)
          .HasConversion(
              v => (v ? 'r' : 'w'),
              v => v.Equals('r') ? true :false);
        modelBuilder
       .Entity<AccPoint>()
       .Property(e => e.IsHexPass)
          .HasConversion(
              v => (v ? 'y' : 'n'),
              v => v.Equals('n') ? false : true);
        modelBuilder
     .Entity<AccPoint>()
     .Property(e => e.U1)
        .HasConversion(
            v => (v ? 1 : 0),
            v => v.Equals(0) ? false : true);
    }
    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = new CancellationToken()) {
        return base.SaveChangesAsync(cancellationToken);
    }
    public IDevicesQueries DevicesQueries { get; private set; }
}
public class DevicesQueries : IDevicesQueries 
{
    private DevicesContext? _dbContext;

    public virtual async Task<IEnumerable<VirtualPort>?> ListPorts(string ip = "",CancellationToken cancellationToken = new CancellationToken())
    {
        var result = (IQueryable<VirtualPort>?) _dbContext?.VirtualPorts.Where(p => p.NetAddress.Equals(ip)).OrderByDescending(o => o.TypeVirtualPort)
                            .Include(a => a.AccPoints).ThenInclude(p => p.DevTypes);
        
        return await result.ToListAsync();
    }
   
    public void SetDbContext(DevicesContext dbContext) {
        _dbContext = dbContext;
    }
}
