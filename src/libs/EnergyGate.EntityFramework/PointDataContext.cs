using Microsoft.EntityFrameworkCore;
using EnergyGate.Domen;
using Microsoft.Extensions.Logging;
using EnergyGate.EntityFramework.Abstractions;

namespace EnergyGate.EntityFramework;

/// <summary>
///  Служебный класс для работы с контекстом и соединением к БД
/// </summary>
public class PointDataContext : DbContext, IPointDataContext
{
    public int AccPointId { get; set; }
    public DbSet<Error> Errors { get; set; }   
    protected readonly ILogger<IPointDataContext>? _logger;
    public PointDataContext(DbContextOptions<PointDataContext> options) : base(options) { }
    
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder
            .Entity<Error>()
            .HasQueryFilter(f => f.AccPointId.Equals(AccPointId));
    }

}
