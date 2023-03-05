using Microsoft.EntityFrameworkCore;
using EnergyGate.EntityFramework.Abstractions;

namespace EnergyGate.EntityFramework;

public class PointDataScopedFactory: IDbContextFactory<PointDataContext>
{
        private const int DefaultAccPointId = -1;

        private readonly IDbContextFactory<PointDataContext> _pooledFactory;
        private readonly int _accPointId;

        public PointDataScopedFactory(
            IDbContextFactory<PointDataContext> pooledFactory,
            IAccPoint accPoint)
        {
            _pooledFactory = pooledFactory;
            _accPointId = accPoint?.AccPointId ?? DefaultAccPointId;
        }

        public PointDataContext CreateDbContext()
        {
            var context = _pooledFactory.CreateDbContext();
            context.AccPointId = _accPointId;
            return context;
        }
}
