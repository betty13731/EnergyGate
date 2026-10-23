using Microsoft.EntityFrameworkCore;
using EnergyGate.Core.Domen.Entities;
using EnergyGate.Core.DataAccess.Interfaces;
namespace EnergyGate.Core.DataAccess.Context;

/// <summary>Контекст показаний приборов power/energy и связанных технических данных.</summary>
public class PointDataContext : DbContext, IPointDataContext
{
    public DbSet<Error> Errors { get; set; }
    public DbSet<Power> Powers { get; set; }
    public DbSet<Energy> Energies { get; set; }
    public DbSet<Voltage> Voltages { get; set; }
    public DbSet<Inquiry> Inquirys {get; set; }
   
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) {  }
    public PointDataContext(DbContextOptions<PointDataContext> options) : base(options) { }
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder
        .Entity<Error>()
        .HasKey(o => new { o.Date, o.AccPointId });

       modelBuilder
      .Entity<Inquiry>()
      .HasKey(o => new { o.Date });

        modelBuilder
        .Entity<Energy>()
        .HasKey(o => new { o.Date, o.AccPointId });

        modelBuilder
        .Entity<Voltage>()
        .HasKey(o => new { o.Date, o.AccPointId });

        modelBuilder
           .Entity<Power>()
           .HasKey(o => new { o.Date, o.AccPointId });

        modelBuilder
        .Entity<Power>()
        .Property(e => e.IsBad)
           .HasConversion(
               v => v ? 'Y' : 'N',
               v => v.Equals('N') ? false : true);

        modelBuilder
           .Entity<Power>()
           .Property(e => e.Auto)
              .HasConversion(
                  v => v ? 'r' : 'w',
                  v => v.Equals('w') ? false : true);    
    }
}
