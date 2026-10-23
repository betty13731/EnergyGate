using EnergyGate.Core.Domen.Entities;
using Microsoft.EntityFrameworkCore;

namespace EnergyGate.Core.DataAccess.Interfaces;
/// <summary>Минимальный контракт доступа к структуре и архиву расчётов.</summary>
public interface IArchivesContext : IAsyncDisposable
{
    DbSet<TreeSchema> TreeSchema { get; }
    DbSet<ArchTreeSchema> ArchTreeSchema { get; }
    DbSet<Arch> Archs { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
