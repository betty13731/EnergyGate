using Microsoft.Extensions.Logging;
using EnergyGate.Common.Options;
namespace EnergyGate.DeviceFactory.Abstractions;

public abstract class BaseDevice : IBaseDevice
{
    private StatusOptions _deviceStatus = new();
    public StatusOptions DeviceStatus 
    {
        get => _deviceStatus;
        protected set 
        {
            _deviceStatus = value;
            _logger?.LogInformation(ToString());
        } 
    }
    protected readonly ILogger<IBaseDevice>? _logger;   
    protected BaseDevice(ILogger<IBaseDevice> logger)
    {
        _logger = logger;
    }
    public override string ToString()
    {
        return $"{this} {DeviceStatus}";
    }
}
