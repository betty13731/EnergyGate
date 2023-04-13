using AutoMapper;
using EnergyGate.Common.Enums;
using EnergyGate.Core.Core.Domen;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using Microsoft.EntityFrameworkCore;
using EnergyGate.Core.DataAccess.Context;

namespace EnergyGate.Core.BusinessLogic.Services;

public class VirtualPortService:IVirtualPortSevice
{
    private readonly IMapper _mapper;
    protected readonly IDbContextFactory<DevicesContext> _dbContextFactory;
    public VirtualPortService(IMapper mapper, IDbContextFactory<DevicesContext> dbContextFactory)
    { 
        _dbContextFactory = dbContextFactory;
        _mapper = mapper;
    }

    public async Task<IEnumerable<VirtualPortDto>?> GetAllPorts(CancellationToken Cancel = new CancellationToken())
    {
        using (var dbContext = await _dbContextFactory.CreateDbContextAsync(Cancel))
        {
            try
            {
                var entities = await dbContext.VirtualPorts.OrderByDescending(o => o.TypeVirtualPort)
                            .Include(a => a.AccPoints).ThenInclude(p => p.DevTypes).Include(a => a.AccPoints).ThenInclude(p => p.Params).ToListAsync();
                return _mapper.Map<List<VirtualPort>, List<VirtualPortDto>>(entities);
            }
            catch (Exception ex) { return new List<VirtualPortDto>();}
        }        
    }
    public async Task<IEnumerable<VirtualPortDto>?> GetPortsByIp(string ip = "", CancellationToken Cancel = new CancellationToken())
    {
        using (var dbContext = await _dbContextFactory.CreateDbContextAsync(Cancel))
        {
            try
            {
                var entities = await dbContext.VirtualPorts.Where(p => p.NetAddress.StartsWith(ip)).OrderByDescending(o => o.TypeVirtualPort)
                            .Include(a => a.AccPoints).ThenInclude(p => p.DevTypes).Include(a => a.AccPoints).ThenInclude(p => p.Params).ToListAsync();
                return _mapper.Map<List<VirtualPort>, List<VirtualPortDto>>(entities);
            }
            catch (Exception ex) { return new List<VirtualPortDto>(); }
        }
    }
    public async Task<IEnumerable<VirtualPortDto>?> GetPortsByType(TypeVirtualPort type = TypeVirtualPort.UNKNOWN, CancellationToken Cancel = new CancellationToken())
    {
        using (var dbContext = await _dbContextFactory.CreateDbContextAsync(Cancel))
        {
            try
            {
                var entities = await dbContext.VirtualPorts.Where(p => p.TypeVirtualPort.Equals(type)).OrderByDescending(o => o.TypeVirtualPort)
                            .Include(a => a.AccPoints).ThenInclude(p => p.DevTypes).Include(a => a.AccPoints).ThenInclude(p => p.Params).ToListAsync();
                return _mapper.Map<List<VirtualPort>, List<VirtualPortDto>>(entities);
            }
            catch (Exception ex) { return new List<VirtualPortDto>(); }
        }
    }
    public async Task UpdatePoints(IEnumerable<AccPointDto> range, CancellationToken Cancel = new CancellationToken())
    {
        using (var dbContext = await _dbContextFactory.CreateDbContextAsync(Cancel))
        {
            try
            {
                var entities = _mapper.Map<IEnumerable<AccPointDto>, IEnumerable<AccPoint>>(range).ToList();
                foreach (var entity in entities)
                {
                    try
                    {
                        var response = await dbContext.AccPoints.Where(p => p.Id == entity.Id).ExecuteUpdateAsync(s => s
                           .SetProperty(b => b.LogDate, b => entity.LogDate)
                            .SetProperty(b => b.DeviceDate, b => entity.DeviceDate), Cancel);
                    }
                    catch (Exception ex)
                    { }
                }
            }
            catch (Exception ex) { return; }
        }
    }
}
