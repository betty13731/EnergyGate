using Microsoft.EntityFrameworkCore;
using EnergyGate.Domen;

namespace EnergyGate.EntityFramework;

/// <summary>
///  Служебный класс для работы с контекстом и соединением к БД
/// </summary>
public class ApplicationContext : DbContext,IApplicationContext
{
    public DbSet<ComPorts> ComPorts{ get; set; }
    public DbSet<Devices> Devices { get; set; }
    public DbSet<Errors> Errors { get; set; }

    public ApplicationContext() { }
    public ApplicationContext(DbContextOptions<ApplicationContext> options) : base(options)
    {
    }
}
