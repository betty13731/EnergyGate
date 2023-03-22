using EnergyGate.Domen;
using Microsoft.EntityFrameworkCore;

namespace EnergyGate.EntityFramework.Abstractions;

public interface IPointDataContext
{  
    DbSet<Error> Errors { get; set; }  
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = new CancellationToken());
}
public interface IAccPoint
{
    int AccPointId { get; set; }
}
public interface IPointDbHelper {
    
    Task<bool> ExecuteBatchCommand(IEnumerable<PointDbCommandContext> pointDatas,CancellationToken Cancel = default);
}