using AutoMapper;
using EnergyGate.Common.Enums;
using EnergyGate.Core.Domen.Entities;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using Microsoft.EntityFrameworkCore;
using EnergyGate.Core.DataAccess.Context;
namespace EnergyGate.Core.BusinessLogic.Services;

/// <summary>Читает конфигурацию портов и вложенные точки одним набором запросов.</summary>
public class VirtualPortService:IVirtualPortService
{
    private readonly IMapper _mapper;
    protected readonly IDbContextFactory<DevicesContext> _dbContextFactory;
    public VirtualPortService(IMapper mapper, IDbContextFactory<DevicesContext> dbContextFactory)
    { 
        _dbContextFactory = dbContextFactory;
        _mapper = mapper;
    }

    public async Task<IEnumerable<VirtualPortDto>?> GetAllPorts(CancellationToken Cancel = default)
    {
        using var dbContext = await _dbContextFactory.CreateDbContextAsync(Cancel);

        var entities = await dbContext.VirtualPorts
                    .AsNoTracking()
                    .AsSplitQuery()
                    .OrderByDescending(o => o.Family)
                    .Include(a => a.AccPoints).ThenInclude(p => p.DevTypes)
                    .Include(a => a.AccPoints).ThenInclude(p => p.Params)
                    .ToListAsync(Cancel);

        return _mapper.Map<List<VirtualPortDto>>(entities);
    }
    public async Task<IEnumerable<VirtualPortDto>?> GetPortsByIp(string ip = "", CancellationToken Cancel = default)
    {
        if (string.IsNullOrWhiteSpace(ip))
            return await GetAllPorts(Cancel);

        using var dbContext = await _dbContextFactory.CreateDbContextAsync(Cancel);

        // SplitQuery предотвращает декартово умножение коллекций DevTypes и Params.
        var entities = await dbContext.VirtualPorts
                    .AsNoTracking()
                    .AsSplitQuery()
                    .Where(p => p.NetAddress.StartsWith(ip))
                    .OrderByDescending(o => o.Family)
                    .Include(a => a.AccPoints).ThenInclude(p => p.DevTypes)
                    .Include(a => a.AccPoints).ThenInclude(p => p.Params)
                    .ToListAsync(Cancel);

        return _mapper.Map<List<VirtualPortDto>>(entities);
    }
    public async Task<IEnumerable<VirtualPortDto>?> GetPortsByType(PortsFamily type = PortsFamily.UNKNOWN, CancellationToken Cancel = default)
    {
        using var dbContext = await _dbContextFactory.CreateDbContextAsync(Cancel);

        var entities = await dbContext.VirtualPorts
                    .AsNoTracking()
                    .AsSplitQuery()
                    .Where(p => p.Family == type)
                    .OrderByDescending(o => o.Family)
                    .Include(a => a.AccPoints).ThenInclude(p => p.DevTypes)
                    .Include(a => a.AccPoints).ThenInclude(p => p.Params)
                    .ToListAsync(Cancel);

        return _mapper.Map<List<VirtualPortDto>>(entities);
    }

    public async Task UpdatePortCoordinates(int portId, string coordinatesJson, CancellationToken Cancel = default)
    {
        if (portId <= 0)
            throw new ArgumentOutOfRangeException(nameof(portId));
        ArgumentException.ThrowIfNullOrWhiteSpace(coordinatesJson);

        using var dbContext = await _dbContextFactory.CreateDbContextAsync(Cancel);
        var updatedCount = await dbContext.VirtualPorts
            .Where(port => port.Id == portId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(port => port.CoordinatesJson, coordinatesJson), Cancel);

        if (updatedCount == 0)
            throw new KeyNotFoundException($"Virtual port {portId} was not found.");
    }

    public async Task UpdatePoints(IEnumerable<AccPointDto>? range, CancellationToken Cancel = default)
    {
        if (range == null) return;

        using var dbContext = await _dbContextFactory.CreateDbContextAsync(Cancel);

        var entities = _mapper.Map<IEnumerable<AccPoint>>(range).ToList();
        if (!entities.Any()) return;

        foreach (var entity in entities)
        {
            if (entity == null || entity.Id == 0) continue;

            await dbContext.AccPoints.Where(p => p.Id == entity.Id)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(b => b.LogDate, b => entity.LogDate)
                    .SetProperty(b => b.DeviceDate, b => entity.DeviceDate),
                    Cancel);
        }
    }
}
