using EnergyGate.Core.Domen.Entities;
using Microsoft.EntityFrameworkCore;

namespace EnergyGate.Core.DataAccess.Interfaces;

public interface IPointDataContext
{  
    DbSet<Error> Errors { get; set; }
    DbSet<Voltage> Voltages { get; set; }
    DbSet<Power> Powers { get; set; }
    DbSet<Inquiry> Inquirys { get; set; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
