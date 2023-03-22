using EnergyGate.DeviceFactory.Abstractions;
using Microsoft.Extensions.Logging;
using EnergyGate.Domen;
using EnergyGate.EntityFramework.Abstractions;
using EnergyGate.DeviceFactory.Implementation.Base;

namespace EnergyGate.DeviceFactory.Implementation.Port;

public class MoxaPortDevice : VirtualPortDevice {
    public MoxaPortDevice(VirtualPort virtualPortDTO, IPointDbHelper dbHelper, ILogger<IBaseDevice> logger) : base(virtualPortDTO, dbHelper, logger) { }
}