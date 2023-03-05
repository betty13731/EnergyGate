using EnergyGate.EntityFramework.Abstractions;

namespace EnergyGate.DeviceFactory.Services;

public class DeviceService
{
    private readonly IDevicesContext _dbContext;

    public DeviceService(IDevicesContext dbContext)
    {
        _dbContext = dbContext;
    }

}
