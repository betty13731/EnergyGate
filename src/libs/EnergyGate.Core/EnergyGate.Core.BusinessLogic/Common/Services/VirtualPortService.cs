using System.Runtime.CompilerServices;
using AutoMapper;
using EnergyGate.Common.Enums;
using EnergyGate.Core.Domen.Entities;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Extensions;
using Microsoft.EntityFrameworkCore;
using EnergyGate.Core.DataAccess.Context;
using EnergyGate.Core.Domen.Contracts;
namespace EnergyGate.Core.BusinessLogic.Services;

/// <summary>Читает конфигурацию портов и вложенные точки одним набором запросов.</summary>
public class VirtualPortService : IVirtualPortService
{
    private readonly IMapper _mapper;
    protected readonly IDbContextFactory<DevicesContext> _dbContextFactory;
    public VirtualPortService(
        IMapper mapper,
        IDbContextFactory<DevicesContext> dbContextFactory)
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


    public async Task<IReadOnlyList<VirtualPortDto>> GetPortsWithCounterCountsAsync(CancellationToken cancellationToken = default)
    {
        using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var counters = dbContext.AccPoints.IgnoreQueryFilters();
        var ports = await dbContext.VirtualPorts
            .AsNoTracking()
            .OrderByDescending(port => port.Family)
            .Select(port => new
            {
                port.Id,
                port.Name,
                port.NetAddress,
                port.Coordinates,
                port.Location,
                port.Order,
                port.Family,
                port.ReqInterval,
                port.Alias,
                port.Api,
                port.Connect,
                AvailableCounterCount = counters.Count(counter => counter.VirtualPortId == port.Id && counter.Active),
                UnavailableCounterCount = counters.Count(counter => counter.VirtualPortId == port.Id && !counter.Active)
            })
            .ToListAsync(cancellationToken);

        return ports.Select(port => new VirtualPortDto
            {
                Id = port.Id,
                Name = port.Name,
                NetAddress = port.NetAddress,
                Coordinates = port.Coordinates,
                Location = port.Location,
                Order = port.Order,
                Family = port.Family,
                ReqInterval = port.ReqInterval,
                Alias = port.Alias,
                Api = port.Api,
                Connect = port.Connect,
                AvailableCounterCount = port.AvailableCounterCount,
                UnavailableCounterCount = port.UnavailableCounterCount,
                AccPoints = []
            })
            .ToList();
    }

    public async IAsyncEnumerable<VirtualPortAvailabilityDto> CheckPortAvailabilityAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        List<PortAvailabilityTarget> ports;
        await using (var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false))
        {
            var addresses = await dbContext.VirtualPorts
                .AsNoTracking()
                .Select(port => new { port.Id, port.NetAddress })
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            ports = addresses.Select(port => new PortAvailabilityTarget(port.Id, port.NetAddress)).ToList();
        }

        var pendingChecks = ports.Select(CheckPortAvailabilityAsync).ToList();
        while (pendingChecks.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var completedCheck = await Task.WhenAny(pendingChecks).ConfigureAwait(false);
            pendingChecks.Remove(completedCheck);
            yield return await completedCheck.ConfigureAwait(false);
        }
    }

    private static async Task<VirtualPortAvailabilityDto> CheckPortAvailabilityAsync(PortAvailabilityTarget port)
    {
        var status = string.IsNullOrWhiteSpace(port.NetAddress)
            ? new EnergyGate.Common.Abstractions.ObjectStatus { ObjStatus = Status.Failed, Message = "IP-адрес не задан" }
            : await EnergyGate.Common.Abstractions.NetExtensions.GetIPStatus(port.NetAddress).ConfigureAwait(false);

        if (status.ObjStatus == Status.Unknown)
            status.ObjStatus = Status.Failed;

        return new VirtualPortAvailabilityDto(port.Id, status.ObjStatus);
    }

    private sealed record PortAvailabilityTarget(int Id, string? NetAddress);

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

    public async Task ApplyPortCoordinatesAsync(
        int portId,
        PortCoordinatesAction action,
        SchematicPortCoordinates? coordinates,
        CancellationToken cancellationToken = default)
    {
        if (portId <= 0)
            throw new ArgumentOutOfRangeException(nameof(portId));

        switch (action)
        {
            case PortCoordinatesAction.SetSchematic when coordinates is not null:
                new VirtualPortCoordinates { Schematic = coordinates }.Validate();
                break;
            case PortCoordinatesAction.ClearSchematic when coordinates is null:
                break;
            case PortCoordinatesAction.SetSchematic:
            case PortCoordinatesAction.ClearSchematic:
                throw new ArgumentException("Coordinates must be supplied only for SetSchematic.", nameof(coordinates));
            default:
                throw new ArgumentOutOfRangeException(nameof(action));
        }

        using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var port = await dbContext.VirtualPorts.AsTracking().SingleOrDefaultAsync(port => port.Id == portId, cancellationToken)
            ?? throw new KeyNotFoundException($"Virtual port {portId} was not found.");

        port.Coordinates = action == PortCoordinatesAction.ClearSchematic
            ? null
            : new VirtualPortCoordinates { Schematic = coordinates };
        await dbContext.SaveChangesAsync(cancellationToken);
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
