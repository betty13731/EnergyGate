using EnergyGate.Core.Core.Domen;
using Microsoft.EntityFrameworkCore;

namespace EnergyGate.Core.DataAccess.Interfaces;

public interface IDevicesContext
{
    DbSet<VirtualPort> VirtualPorts { get; set; }
    DbSet<AccPoint> AccPoints { get; set; }
    DbSet<DevType> DevTypes { get; set; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = new CancellationToken());
}