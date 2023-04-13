using Microsoft.EntityFrameworkCore;
using EnergyGate.Core.DataAccess.Interfaces;
using EnergyGate.Common.Interfaces;

namespace EnergyGate.Core.DataAccess.Context;

public class PointDataScopedFactory : IDbContextFactory<PointDataContext>
{
    private const int DefaultAccPointId = -1;
    private readonly IPointDbHelper _pointDbHelper;
    private readonly IDbContextFactory<PointDataContext> _pooledFactory;
    private readonly int _accPointId;

    public PointDataScopedFactory(
        IDbContextFactory<PointDataContext> pooledFactory,
        IPointDbHelper dbHelper,
        IAccPoint accPoint)
    {
        _pooledFactory = pooledFactory;
        _pointDbHelper = dbHelper;
        _accPointId = accPoint?.AccPointId ?? DefaultAccPointId;
    }

    public PointDataContext CreateDbContext()
    {
        var context = _pooledFactory.CreateDbContext();
        context.AccPointId = _accPointId;

        //  _pointDbHelper.SetDbContext(context);
        context.DbHelper = _pointDbHelper;
        return context;
    }
}
