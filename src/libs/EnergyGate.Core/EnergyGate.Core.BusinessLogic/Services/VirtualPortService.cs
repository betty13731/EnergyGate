using AutoMapper;
using EnergyGate.Common.Enums;
using EnergyGate.Common.Options;
using EnergyGate.Core.Domen.Entities;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Extensions;
using Microsoft.EntityFrameworkCore;
using EnergyGate.Core.DataAccess.Context;
namespace EnergyGate.Core.BusinessLogic.Services;

/// <summary>Читает конфигурацию портов и вложенные точки одним набором запросов.</summary>
public class VirtualPortService:IVirtualPortService
{
    private readonly IMapper _mapper;
    protected readonly IDbContextFactory<DevicesContext> _dbContextFactory;
    private readonly DbConnectionOptions _dbOptions;
    public VirtualPortService(
        IMapper mapper,
        IDbContextFactory<DevicesContext> dbContextFactory,
        DbConnectionOptions dbOptions)
    { 
        _dbContextFactory = dbContextFactory;
        _mapper = mapper;
        _dbOptions = dbOptions;
    }

    public Task<DatabaseAvailabilityDto> CheckAvailabilityAsync(CancellationToken cancellationToken = default) =>
        _dbContextFactory.CheckAvailabilityAsync(
            "Основная БД",
            _dbOptions.Server ?? string.Empty,
            _dbOptions.Port,
            cancellationToken);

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

    public async Task<IReadOnlyList<VirtualPortDto>> GetPortSummariesAsync(CancellationToken cancellationToken = default)
    {
        using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var entities = await dbContext.VirtualPorts
            .AsNoTracking()
            .OrderByDescending(port => port.Family)
            .ToListAsync(cancellationToken);
        var counterCounts = await dbContext.AccPoints
            .AsNoTracking()
            .GroupBy(counter => counter.VirtualPortId)
            .Select(group => new
            {
                PortId = group.Key,
                Available = group.Count(counter => counter.Active),
                Unavailable = group.Count(counter => !counter.Active)
            })
            .ToDictionaryAsync(count => count.PortId, cancellationToken);

        var ports = _mapper.Map<List<VirtualPortDto>>(entities);
        foreach (var port in ports)
        {
            port.AccPoints = [];
            if (!counterCounts.TryGetValue(port.Id, out var counts))
                continue;
            port.AvailableCounterCount = counts.Available;
            port.UnavailableCounterCount = counts.Unavailable;
        }

        return ports;
    }

    public async Task<IReadOnlyList<PortCounterDto>> GetPortCountersAsync(int portId, CancellationToken cancellationToken = default)
    {
        if (portId <= 0)
            throw new ArgumentOutOfRangeException(nameof(portId));

        using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await dbContext.AccPoints
            .AsNoTracking()
            .Where(counter => counter.VirtualPortId == portId)
            .OrderBy(counter => counter.Order)
            .ThenBy(counter => counter.Id)
            .Select(counter => new PortCounterDto(counter.Id, counter.Name, counter.Addr, counter.Active))
            .ToListAsync(cancellationToken);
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

        var incomingCoordinates = VirtualPortCoordinatesJson.Deserialize(coordinatesJson);
        if (incomingCoordinates.Geographic is null)
            throw new ArgumentException("Geographic coordinates are required.", nameof(coordinatesJson));

        await UpdatePortCoordinatesAsync(portId, coordinates => coordinates.Geographic = incomingCoordinates.Geographic, Cancel);
    }

    public Task ClearPortGeographicCoordinates(int portId, CancellationToken Cancel = default) =>
        UpdatePortCoordinatesAsync(portId, coordinates => coordinates.Geographic = null, Cancel);

    public async Task UpdatePortSchematicCoordinates(
        int portId,
        SchematicPortCoordinatesDto coordinates,
        CancellationToken Cancel = default)
    {
        ArgumentNullException.ThrowIfNull(coordinates);
        var validated = new VirtualPortCoordinatesDto { Schematic = coordinates };
        VirtualPortCoordinatesJson.Validate(validated);

        await UpdatePortCoordinatesAsync(portId, current => current.Schematic = coordinates, Cancel);
    }

    public async Task ClearPortSchematicCoordinates(int portId, CancellationToken Cancel = default)
    {
        await UpdatePortCoordinatesAsync(portId, coordinates => coordinates.Schematic = null, Cancel);
    }

    private async Task UpdatePortCoordinatesAsync(int portId, Action<VirtualPortCoordinatesDto> update, CancellationToken cancel)
    {
        if (portId <= 0)
            throw new ArgumentOutOfRangeException(nameof(portId));

        using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancel);
        var port = await dbContext.VirtualPorts.AsTracking().SingleOrDefaultAsync(port => port.Id == portId, cancel)
            ?? throw new KeyNotFoundException($"Virtual port {portId} was not found.");

        var coordinates = VirtualPortCoordinatesJson.Deserialize(port.CoordinatesJson);
        update(coordinates);
        port.CoordinatesJson = coordinates.Geographic is null && coordinates.Schematic is null
            ? null
            : VirtualPortCoordinatesJson.Serialize(coordinates);
        await dbContext.SaveChangesAsync(cancel);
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
