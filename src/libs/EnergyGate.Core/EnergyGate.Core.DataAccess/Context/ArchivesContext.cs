using EnergyGate.Core.Domen.Entities;
using Microsoft.EntityFrameworkCore;
using EnergyGate.Core.DataAccess.Interfaces;

namespace EnergyGate.Core.DataAccess.Context;

/// <summary>Контекст структуры шаблонов и архивных снимков расчёта.</summary>
public class ArchivesContext : DbContext, IArchivesContext
{
    public DbSet<TreeSchema> TreeSchema => Set<TreeSchema>();
    public DbSet<ArchTreeSchema> ArchTreeSchema => Set<ArchTreeSchema>();
    public DbSet<Arch> Archs => Set<Arch>();
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    { }
    public ArchivesContext(DbContextOptions<ArchivesContext> options) :
        base(options)
    { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new ArchConfiguration());
        modelBuilder.ApplyConfiguration(new TreeSchemaConfiguration());
        modelBuilder.ApplyConfiguration(new ArchTreeSchemaConfiguration());
    }

}
