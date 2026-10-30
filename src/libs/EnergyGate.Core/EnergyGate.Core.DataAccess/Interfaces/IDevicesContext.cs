using EnergyGate.Core.Domen.Entities;
using Microsoft.EntityFrameworkCore;

namespace EnergyGate.Core.DataAccess.Interfaces;

/// <summary>Контракт доступа к виртуальным портам, точкам учёта и типам приборов.</summary>
public interface IDevicesContext : IAsyncDisposable
{
    DbSet<VirtualPort> VirtualPorts { get; set; }
    DbSet<AccPoint> AccPoints { get; set; }
    DbSet<DevType> DevTypes { get; set; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}