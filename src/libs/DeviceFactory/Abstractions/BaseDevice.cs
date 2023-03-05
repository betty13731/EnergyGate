using Microsoft.Extensions.Logging;
namespace EnergyGate.DeviceFactory.Abstractions;

public abstract class BaseDevice : IBaseDevice
{
    public bool Status { get; protected set; }
    protected readonly ILogger<IBaseDevice>? _logger;
   
    protected BaseDevice(ILogger<IBaseDevice> logger)
    {
        _logger = logger;
    }
}
