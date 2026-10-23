using EnergyGate.Core.Domen.Entities;
using Microsoft.EntityFrameworkCore;

namespace EnergyGate.Core.DataAccess.Interfaces;

/// <summary>Минимальный контракт чтения и записи измерений приборов.</summary>
public interface IPointDataContext : IAsyncDisposable
{  
    DbSet<Error> Errors { get; set; }
    DbSet<Voltage> Voltages { get; set; }
    DbSet<Power> Powers { get; set; }
    DbSet<Inquiry> Inquirys { get; set; }
    DbSet<Energy> Energies { get; set; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
